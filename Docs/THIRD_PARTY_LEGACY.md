> Historical snapshot preserved during the direct-Git cleanup. Links have been adjusted for this location; see `Assets/ThirdParty/README.md` for current instructions.

# ThirdParty — downloaded 3D models

This folder is the destination for the **complete 12-link model collection**.
The authoritative per-model catalog is
[`scripts/model_catalog.json`](../scripts/model_catalog.json), and the
human-readable checklist is [`Docs/MODEL_INVENTORY.md`](MODEL_INVENTORY.md).
Import and licence instructions are in
[`MODELS_DOWNLOAD.md`](MODELS_DOWNLOAD.md).

## Layout

```
ThirdParty/
├── Vinish/
│   ├── Cars/             <- packs 1–5, one folder per car pack
│   ├── Worlds/           <- pack 6: 8 worlds, full scenes + separate pieces
│   ├── Cities/           <- pack 11: manhattan/, los-angeles/, miami/
│   ├── Garage/           <- pack 7
│   ├── Parts/            <- pack 8
│   ├── Engines/          <- pack 9
│   └── Mining/           <- pack 10
└── Quaternius/Characters/ <- pack 12, complete free pack (CC0)
```

Run the downloader on your own machine or through the repository-root
[GitHub Actions workflow](../.github/workflows/download-models.yml). The
sandbox itself cannot reach the model hosts:

```bash
cd reference/Zeeshanz103-Racing-game
python3 scripts/download_models.py --list
python3 scripts/download_models.py --all --discover
```

`--discover` reads the published Vinish source pages and attempts the Racing
Worlds and Real US Cities GLBs as well as the car/parts packs. Use
`--report model-report.json` for a machine-readable checklist and
`--allow-incomplete` only when a CI job must upload a partial artifact. For
Quaternius choose the complete **free Standard** pack (6 base models + 20
hairstyle variants), not a paid Source/patron kit. See
`MODELS_DOWNLOAD.md` for the Actions artifact instructions.

## Git / size policy

- The complete GLB collection is estimated at **about 0.67–0.71 GB downloaded**
  (Vinish ~648 MB plus the Quaternius Standard ZIP ~58 MB; `--archives` is the
  lower estimate). Additional formats and unzipping need more disk space.
  **Do not commit all model binaries to public GitHub.** Keep the downloaded
  collection local unless you intentionally need to version specific files.
- Downloaded Vinish GLB/ZIP files and Quaternius FBX/glTF/archive files are
  git-ignored. Empty `.gitkeep` files, this README and `CREDITS.md` remain
  tracked.
- To version a specific model intentionally, use `git add -f <path>` and
  include its license/credit information.
- Keep each pack's `CREDITS.txt` (inside ZIPs) next to its files. Vinish is
  **CC BY 4.0** (credit required); Quaternius is **CC0**.
- Unity imports GLB through **glTFast** (`com.unity.cloud.gltfast`, already in
  `Packages/manifest.json`). See `MODELS_DOWNLOAD.md` for the car prefab
  and map-import steps.
