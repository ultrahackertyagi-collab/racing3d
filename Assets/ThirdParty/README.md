# ThirdParty — downloaded 3D models

This directory contains the uploaded model collection for the Unity project.
The inventory reference is [`scripts/model_catalog.json`](../../scripts/model_catalog.json);
check the required files before building. Vinish models are CC BY 4.0 and
Quaternius models are CC0; see [`CREDITS.md`](CREDITS.md).

## Layout

```
Assets/ThirdParty/
├── Vinish/
│   ├── Cars/
│   ├── Cities/
│   │   ├── manhattan/midtown-manhattan.glb
│   │   ├── los-angeles/downtown-los-angeles.glb
│   │   └── miami/brickell-miami.glb
│   ├── Worlds/
│   ├── Garage/
│   ├── Parts/
│   ├── Engines/
│   └── Mining/
└── Quaternius/Characters/
```

## Direct Git storage

Model binaries are stored directly in Git. **No `git lfs pull` is required.**
Do not replace a binary with a text LFS pointer. A small text file with a
`.glb` extension is not a valid model; verify the binary header before Unity
import.

From the repository root, run:

```bash
python3 - <<'PY'
from pathlib import Path
bad = []
for path in Path("Assets/ThirdParty").rglob("*.glb"):
    with path.open("rb") as handle:
        if handle.read(4) != b"glTF":
            bad.append(str(path))
if bad:
    raise SystemExit("Non-binary GLB files:\n" + "\n".join(bad))
print("Binary GLB headers verified.")
PY
```

The catalog remains the inventory reference; this README does not claim that
every catalog entry has been validated or that Unity compilation/APK generation
has been performed.
