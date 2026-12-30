#!/usr/bin/env python3
"""Download the complete model catalog from Docs/MODELS_DOWNLOAD.md.

Run this on your own machine or on GitHub Actions. The GitHub Actions workflow
can reach the model hosts even when the Arena sandbox cannot.

    cd reference/Zeeshanz103-Racing-game
    python3 scripts/download_models.py --list     # complete inventory, no download
    python3 scripts/download_models.py --all      # every model (also the default)
    python3 scripts/download_models.py --required # gameplay-required packs only
    python3 scripts/download_models.py --archives # use published ZIPs where available
    python3 scripts/download_models.py --all --discover --report model-report.json

The catalog is scripts/model_catalog.json. It includes full scenes and their
separately listed pieces. Nodes inside a full scene are not separate downloads.

Direct GLB URLs marked as verified come from the Sports Cars / Supercars pages.
With --discover, the downloader reads the published source pages and matches
model preview image paths to their corresponding .glb files. This also enables
the Racing Worlds and Real US Cities packs. A failed URL is reported with its
source page for manual download; no model is silently skipped.

Quaternius requires the complete FREE Standard pack from its official page.
The paid Source/patron kits are not required. CI can upload a partial artifact,
but its report remains incomplete until that free pack is supplied.

Licences: Vinish.Dev = CC BY 4.0 (credit required, see
Assets/ThirdParty/CREDITS.md). Quaternius = CC0.
"""
import argparse
import html
import json
import os
import re
import sys
import urllib.parse
import urllib.request
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
THIRD_PARTY = os.path.join(ROOT, "Assets", "ThirdParty")
CATALOG = os.path.join(os.path.dirname(os.path.abspath(__file__)), "model_catalog.json")
PREVIEW_URL_RE = re.compile(
    r"https?://[^\s\"'<>]+?\.(?:webp|png|jpe?g)(?:\?[^\s\"'<>]*)?",
    re.IGNORECASE,
)


def load_catalog():
    with open(CATALOG, encoding="utf-8") as handle:
        catalog = json.load(handle)
    packs = catalog["packs"]
    numbers = [pack["number"] for pack in packs]
    ids = [pack["id"] for pack in packs]
    if sorted(numbers) != list(range(1, 13)):
        raise ValueError("Catalog must contain exactly links 1 through 12")
    if len(ids) != len(set(ids)):
        raise ValueError("Catalog pack ids must be unique")
    for pack in packs:
        if pack["download"]["kind"] not in {"glb", "manual"}:
            raise ValueError("Unknown download kind for " + pack["id"])
        if pack["download"]["kind"] == "glb":
            for model in pack["models"]:
                if not model.get("slug"):
                    raise ValueError("GLB model is missing a slug: " + pack["id"])
    return catalog


def pack_count(pack):
    # Quaternius displays 26 entries (6 base + 20 hairstyles), while its
    # catalog has two group entries because individual filenames are in the pack.
    return pack.get("model_count", len(pack["models"]))


def destination(folder):
    return os.path.join(THIRD_PARTY, *folder.split("/"))


def display_destination(folder):
    return "Assets/ThirdParty/" + folder.rstrip("/") + "/"


def relative_path(path):
    return os.path.relpath(path, ROOT).replace(os.sep, "/")


def model_page(pack, model):
    return model.get("page", pack["page"])


def model_folder(pack, model):
    return model.get("folder", pack["folder"])


def model_glb_url(pack, model, discovered=None):
    if discovered and model.get("slug"):
        key = (pack["id"], model_folder(pack, model), model["slug"])
        if key in discovered:
            return discovered[key]
    download = pack["download"]
    if download["kind"] != "glb" or not model.get("slug"):
        return None
    return download["url_base"].rstrip("/") + "/" + model["slug"] + ".glb"


def validate_file(path, filename=None):
    """Reject HTML error pages and truncated files before they are saved."""
    name = (filename or os.path.basename(path)).lower()
    if name.endswith(".glb"):
        with open(path, "rb") as handle:
            header = handle.read(12)
        if len(header) != 12 or header[:4] != b"glTF":
            raise ValueError("response is not a GLB file")
        version = int.from_bytes(header[4:8], "little")
        declared_length = int.from_bytes(header[8:12], "little")
        if version != 2:
            raise ValueError("GLB is not glTF 2.0")
        if declared_length != os.path.getsize(path):
            raise ValueError("GLB length header does not match the download")
    elif name.endswith(".zip"):
        if not zipfile.is_zipfile(path):
            raise ValueError("response is not a valid ZIP archive")


def download(url, dest_dir, filename=None):
    """Download atomically; a failed/partial file is never treated as complete.

    Returns (success, error_message). Existing files are validated too, so a
    previously saved HTML error page cannot be mistaken for a model.
    """
    os.makedirs(dest_dir, exist_ok=True)
    name = filename or os.path.basename(url.rstrip("/"))
    dest = os.path.join(dest_dir, name)
    if os.path.exists(dest) and os.path.getsize(dest) > 0:
        try:
            validate_file(dest, name)
            print("  skip (exists): " + dest)
            return True, ""
        except Exception as error:
            print("  existing file is invalid; downloading again: {}".format(error))
    partial = dest + ".part"
    print("  downloading: " + url)
    try:
        request = urllib.request.Request(url, headers={"User-Agent": "VelocityRush/1.0"})
        with urllib.request.urlopen(request, timeout=120) as response, open(partial, "wb") as output:
            while True:
                chunk = response.read(1024 * 256)
                if not chunk:
                    break
                output.write(chunk)
        if os.path.getsize(partial) == 0:
            raise ValueError("empty response")
        validate_file(partial, name)
        os.replace(partial, dest)
        print("  saved: {} ({:.1f} MB)".format(dest, os.path.getsize(dest) / 1e6))
        return True, ""
    except Exception as error:  # report and continue to the next catalog entry
        if os.path.exists(partial):
            os.remove(partial)
        print("  FAILED: {}".format(error))
        print("  -> use the source page in the manual list below")
        return False, str(error)


def fetch_preview_urls(url):
    request = urllib.request.Request(url, headers={"User-Agent": "VelocityRush/1.0"})
    with urllib.request.urlopen(request, timeout=45) as response:
        charset = response.headers.get_content_charset() or "utf-8"
        text = response.read().decode(charset, errors="replace")
    return [html.unescape(match) for match in PREVIEW_URL_RE.findall(text)]


def glb_from_preview(url):
    parts = urllib.parse.urlsplit(url)
    if not parts.path.lower().endswith((".webp", ".png", ".jpg", ".jpeg")):
        return None
    return urllib.parse.urlunsplit(
        (parts.scheme, parts.netloc, parts.path.rsplit(".", 1)[0] + ".glb", "", "")
    )


def discover_glb_urls(packs):
    """Map catalog models to GLB URLs published beside their preview images.

    The key includes the destination folder because City Traffic Set occurs in
    all three city folders with the same slug but a different source path.
    """
    discovered = {}
    errors = []
    for pack in packs:
        if not any(model.get("slug") for model in pack["models"]):
            continue
        pages = []
        for page in [pack["page"]] + [model_page(pack, model) for model in pack["models"]]:
            if page and page not in pages:
                pages.append(page)
        for page in pages:
            try:
                previews = fetch_preview_urls(page)
            except Exception as error:
                message = str(error)
                errors.append({"page": page, "error": message})
                print("  source-page discovery failed: {} ({})".format(page, message))
                continue
            for preview in previews:
                slug = os.path.splitext(os.path.basename(urllib.parse.urlsplit(preview).path))[0]
                glb_url = glb_from_preview(preview)
                if not glb_url:
                    continue
                for model in pack["models"]:
                    if model.get("slug") != slug:
                        continue
                    if page != pack["page"] and model_page(pack, model) != page:
                        continue
                    key = (pack["id"], model_folder(pack, model), slug)
                    discovered[key] = glb_url
    return discovered, errors


def print_plan(packs, archives):
    total = sum(pack_count(pack) for pack in packs)
    print("Catalog: {} packs, {} model entries -> {}".format(len(packs), total, THIRD_PARTY))
    print("Full scenes and separately listed pieces are included; internal nodes are not separate files.")
    for pack in packs:
        download_info = pack["download"]
        print("\n[{number}/12] {title} — {count} entries".format(
            number=pack["number"], title=pack["title"], count=pack_count(pack)))
        print("  Source: " + pack["page"])
        print("  Destination: " + display_destination(pack["folder"]))
        if download_info["kind"] == "manual":
            print("  MANUAL: download every listed model from its source page (viewer -> Download -> GLB).")
        elif archives and download_info.get("archives"):
            print("  ZIP mode (published archives):")
            for archive in download_info["archives"]:
                print("    {} -> {}".format(archive["url"], display_destination(pack["folder"])))
        else:
            status = "verified direct GLB links" if download_info.get("verified") else "best-effort GLB URLs; source-page fallback on failure"
            print("  GLB mode: " + status)
        for model in pack["models"]:
            folder = model_folder(pack, model)
            source = model_page(pack, model)
            label = model["name"]
            if model.get("slug"):
                label += " [{}]".format(model["slug"])
            print("  - {} ({}) -> {}".format(label, model["kind"], display_destination(folder)))
            if download_info["kind"] == "glb" and not (archives and download_info.get("archives")):
                print("      {}".format(model_glb_url(pack, model)))
            elif download_info["kind"] == "manual":
                print("      " + source)
        if pack.get("note"):
            print("  Note: " + pack["note"])


def write_report(path, report):
    absolute = os.path.abspath(path)
    os.makedirs(os.path.dirname(absolute), exist_ok=True)
    temporary = absolute + ".tmp"
    with open(temporary, "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2, ensure_ascii=False)
        handle.write("\n")
    os.replace(temporary, absolute)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    selection = parser.add_mutually_exclusive_group()
    selection.add_argument("--all", action="store_true", help="download every model (default; kept for compatibility)")
    selection.add_argument("--required", action="store_true", help="only packs marked required_for_game")
    parser.add_argument("--archives", action="store_true", help="use published ZIPs instead of individual GLBs where available")
    parser.add_argument("--discover", action="store_true", help="discover Vinish GLB URLs from published source pages")
    parser.add_argument("--report", metavar="PATH", help="write a machine-readable download report")
    parser.add_argument("--allow-incomplete", action="store_true", help="exit zero after reporting missing/failed downloads (for CI artifact upload)")
    parser.add_argument("--list", action="store_true", help="print the complete plan without downloading")
    args = parser.parse_args()

    catalog = load_catalog()
    packs = [pack for pack in catalog["packs"] if not args.required or pack["required_for_game"]]
    if args.list:
        print_plan(packs, args.archives)
        return

    discovered = {}
    discovery_errors = []
    if args.discover:
        discovered, discovery_errors = discover_glb_urls(packs)

    ok = 0
    failed = 0
    entries_ok = 0
    manual = []
    files = []
    failures = []
    archive_warnings = []

    for pack in packs:
        info = pack["download"]
        if info["kind"] == "manual" and not args.discover:
            for model in pack["models"]:
                manual.append((pack, model, None))
            continue

        # Sports Cars and Supercars also publish complete ZIPs. Use them when
        # requested; if an archive fails, try the individual GLB fallback.
        use_archives = args.archives and bool(info.get("archives"))
        if use_archives:
            archive_failed = False
            for archive in info["archives"]:
                archive_path = os.path.join(destination(pack["folder"]), archive["filename"])
                success, error = download(archive["url"], destination(pack["folder"]), archive["filename"])
                files.append({
                    "pack": pack["id"],
                    "model": pack["title"] + " archive",
                    "url": archive["url"],
                    "path": relative_path(archive_path),
                    "status": "downloaded" if success else "failed",
                    "error": error,
                })
                if success:
                    ok += 1
                else:
                    archive_failed = True
                    archive_warnings.append({"url": archive["url"], "error": error})
            if not archive_failed:
                entries_ok += len(pack["models"])
                continue

        for model in pack["models"]:
            url = model_glb_url(pack, model, discovered if args.discover else None)
            if not url:
                manual.append((pack, model, None))
                continue
            folder = model_folder(pack, model)
            filename = model["slug"] + ".glb" if model.get("slug") else None
            model_path = os.path.join(destination(folder), filename) if filename else display_destination(folder)
            success, error = download(url, destination(folder), filename)
            files.append({
                "pack": pack["id"],
                "model": model["name"],
                "url": url,
                "path": relative_path(model_path) if filename else model_path,
                "status": "downloaded" if success else "failed",
                "error": error,
            })
            if success:
                ok += 1
                entries_ok += 1
            else:
                failed += 1
                manual.append((pack, model, url))
                failures.append({"pack": pack["id"], "model": model["name"], "url": url, "error": error})

    total = sum(pack_count(pack) for pack in packs)
    incomplete = failed > 0 or bool(manual) or entries_ok != total
    print("\nDirect files: {} ok, {} failed. Catalog entries complete: {}/{}.".format(ok, failed, entries_ok, total))
    if discovery_errors:
        print("\nSource-page discovery warnings: {}".format(len(discovery_errors)))
    if archive_warnings:
        print("\nArchive fallback warnings: {} (individual GLBs were attempted).".format(len(archive_warnings)))
    if manual:
        print("\nManual downloads still needed (the complete collection is not finished until these are done):")
        for pack, model, attempted in manual:
            print("  - {} | {} | {} | -> {}".format(
                pack["title"], model["name"], model_page(pack, model),
                display_destination(model_folder(pack, model))))
            if attempted:
                print("      failed URL: " + attempted)
        if packs and any(pack["download"]["kind"] == "manual" for pack in packs):
            print("  For Quaternius, download the complete FREE Standard pack; do not substitute a paid Source kit.")

    print("\nNext: unzip any .zip files if you used --archives, then see Docs/MODELS_DOWNLOAD.md")
    print("for Unity import steps. Keep the CC BY 4.0 credits in Assets/ThirdParty/CREDITS.md")
    print("and add them to the in-game Credits screen. Full inventory: Docs/MODEL_INVENTORY.md")

    if args.report:
        report = {
            "complete": not incomplete,
            "selection": "required" if args.required else "all",
            "archives": args.archives,
            "discovery": args.discover,
            "packs": len(packs),
            "catalog_entries": total,
            "entries_ok": entries_ok,
            "entries_remaining": total - entries_ok,
            "files_ok": ok,
            "failed": failed,
            "manual": len(manual),
            "files": files,
            "failures": failures,
            "manual_downloads": [
                {
                    "pack": pack["id"],
                    "model": model["name"],
                    "source": model_page(pack, model),
                    "destination": display_destination(model_folder(pack, model)),
                    "attempted_url": attempted,
                }
                for pack, model, attempted in manual
            ],
            "discovery_errors": discovery_errors,
            "archive_warnings": archive_warnings,
        }
        try:
            write_report(args.report, report)
            print("Report: " + os.path.abspath(args.report))
        except Exception as error:
            print("Could not write report: {}".format(error))
            sys.exit(1)

    if incomplete and not args.allow_incomplete:
        sys.exit(1)


if __name__ == "__main__":
    main()
