# ThirdParty — downloaded 3D models

This folder is the destination for the **complete 12-link model collection**.
The authoritative per-model catalog is
[`scripts/model_catalog.json`](../../scripts/model_catalog.json), and the
human-readable checklist is [`Docs/MODEL_INVENTORY.md`](../../Docs/MODEL_INVENTORY.md).
Import and licence instructions are in
[`Docs/MODELS_DOWNLOAD.md`](../../Docs/MODELS_DOWNLOAD.md).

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

Run the downloader directly on the Oracle VM; the current task does not use a
GitHub Actions workflow. The sandbox cannot reach the model hosts or signed LFS
payload host:

```bash
cd /home/ubuntu/racing3d
git lfs install
git fetch origin
git lfs pull
cd reference/Zeeshanz103-Racing-game
python3 scripts/download_models.py --list
python3 scripts/download_models.py --all --discover
```

A 132–133-byte `.glb` file is an LFS pointer, not a model. Verify binary headers
before Unity import; see `Docs/REPO_MODEL_GAME.md`.

`--discover` reads the published Vinish source pages and attempts the Racing
Worlds and Real US Cities GLBs as well as the car/parts packs. Use
`--report model-report.json` for a machine-readable checklist and
`--allow-incomplete` only when a CI job must upload a partial artifact. For
Quaternius choose the complete **free Standard** pack (6 base models + 20
hairstyle variants), not a paid Source/patron kit. See
`Docs/REPO_MODEL_GAME.md` for direct-VM Unity generation and validation.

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
  `Packages/manifest.json`). See `Docs/MODELS_DOWNLOAD.md` for the car prefab
  and map-import steps.
