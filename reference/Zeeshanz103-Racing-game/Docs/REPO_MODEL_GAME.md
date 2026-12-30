# Repo models → playable Unity prototype

## Current status (2026-12-30)

This pass adds code for using the repository's own Vinish car and city models:

- `Velocity Rush → Import Repo Models & Create Game` imports supported binary models and creates model-based car prefabs.
- Manhattan, Los Angeles and Miami definitions are generated from the three full-city GLBs.
- The existing `CarController`, input, chase camera, HUD, `RaceManager`, `WaypointCircuit` and AI cars are reused.
- The main menu has **OPEN WORLD → Free Drive / Mission / Open World Race** for a selected city.

**This is not yet a validated release build.** The Arena sandbox has no Unity Editor and could not materialize Git LFS payloads. PR #3 is merged, but GitHub's normal files API still shows LFS pointer text for the models. Run the importer on the Oracle VM where the binary collection exists, then perform the Play Mode checks below.

The current open-world scene loads **one selected city at a time**. Stitching all three cities into one continuous map, district/block streaming, traffic AI and the complete mission campaign are still future work. The Quaternius complete-pack/hairstyle issue remains deferred as requested; this pass does not claim those 20 hairstyles were acquired.

## 1. Direct commands on the Oracle VM (no workflow)

Run these in the VM terminal, not in GitHub Actions:

```bash
cd /home/ubuntu/racing3d

# git-lfs is needed to turn the repository's pointer files into actual GLB/FBX bytes.
sudo apt-get update
sudo apt-get install -y git-lfs
git lfs install
git fetch origin
git lfs pull

cd reference/Zeeshanz103-Racing-game

# Re-check/fill the catalog if the VM does not already have the collection.
python3 scripts/download_models.py --all --discover \
  --report model-report.json --allow-incomplete

# Show the actual binary/model checklist; do not rely only on pointer-file counts.
python3 - <<'PY'
from pathlib import Path
root = Path('Assets/ThirdParty/Vinish')
files = sorted(root.rglob('*.glb'))
binary = []
for path in files:
    with path.open('rb') as stream:
        header = stream.read(12)
    if len(header) == 12 and header[:4] == b'glTF' and int.from_bytes(header[4:8], 'little') == 2:
        binary.append(path)
print('GLB files:', len(files), 'binary GLBs:', len(binary))
for name in ('midtown-manhattan.glb', 'downtown-los-angeles.glb', 'brickell-miami.glb'):
    matches = [p for p in binary if p.name == name]
    print(name, 'OK' if matches else 'MISSING')
PY
```

The earlier VM report was **169 direct GLBs OK, 0 failed**, but that is not proof of Unity validity or of all 195 catalog entries. Check the report and the binary check above. A missing/LFS-pointer file must be fetched before Unity import; do not rename a pointer to `.glb` and import it.

## 2. Generate the game content in Unity

1. Open `reference/Zeeshanz103-Racing-game` with **Unity 2022.3.62f1 LTS**. Let Package Manager resolve URP 14.0.11 and glTFast 6.13.0.
2. Set **Edit → Project Settings → Player → Other Settings → Active Input Handling = Both** if Unity asks for it.
3. Wait until all C# scripts compile without errors.
4. Choose **Velocity Rush → Import Repo Models & Create Game**.
   - The command first creates the existing prototype/menu/race systems.
   - It validates GLB/FBX headers, imports supported files under `Assets/ThirdParty`, and creates car/city prefabs under `Assets/Resources/Models`.
   - It creates `Assets/Resources/Data/OpenWorld` definitions and `Assets/Scenes/OpenWorld.unity`, then adds that scene to Build Settings.
   - If binary cars or any of the three full-city GLBs are absent, it stops with an error instead of silently generating a primitive replacement or substituting another city.
5. Open `Assets/Scenes/MainMenu.unity`, press **Play**, then choose **OPEN WORLD**, a city, and one of **FREE DRIVE**, **MISSION**, or **OPEN WORLD RACE**.

Generated prefabs, scenes and data are local Unity products. Do not commit a several-hundred-MB generated collection accidentally; keep source credits and the reproducible importer in Git.

## 3. Android APK build on the Oracle VM

After the model import and Play Mode checks, use Unity **2022.3.62f1** with Android Build Support and an activated Unity license. Set `UNITY_BIN` to the Unity executable on the VM (the path below is only an example):

```bash
cd /home/ubuntu/racing3d/reference/Zeeshanz103-Racing-game
export UNITY_BIN=/opt/unity/Editor/Unity  # adjust to the actual VM installation

"$UNITY_BIN" -batchmode -nographics -quit \
  -projectPath "$PWD" \
  -executeMethod VelocityRush.EditorTools.AndroidBuild.Build \
  -buildPath "$PWD/build/Android/VelocityRush.apk" \
  -logFile -

ls -lh "$PWD/build/Android/VelocityRush.apk"
```

`AndroidBuild.Build` now preserves existing generated/model-based scenes. On a fresh clone it runs the repo-model importer when the binary core models are present; otherwise it explicitly falls back to the primitive prototype. A successful APK still requires the actual Unity/Android build and device validation.

## 4. GitHub Actions Android build

After this branch is merged to `main`, the root `.github/workflows/android.yml`
runs on pushes to `main` and can also be dispatched manually. It materializes
Git LFS models, builds the nested Unity project with Unity 2022.3.62f1, and
uploads the `velocity-rush-android` artifact. Configure `UNITY_LICENSE`,
`UNITY_EMAIL`, `UNITY_PASSWORD`, and optionally `UNITY_SERIAL` as repository
Actions secrets before running it. Credentials should only be stored in the
repository's secret settings, never in chat or source files.

## 5. Required Play Mode validation

- [ ] Console has no script/import errors; the selected car is the imported repo model, not the primitive prototype.
- [ ] Car forward direction matches `CarController` local +Z. If it drives backward, correct the imported visual yaw and wheel positions before tuning physics.
- [ ] Four wheels touch the road, steering/nitro/brake work, and AI cars follow the route without falling through the map.
- [ ] Each city loads its own full-city model. Missing models produce a visible warning; no other city is silently substituted.
- [ ] City/road colliders keep the car on the drivable surface. Approximate box colliders are only a starting point; tune them for the actual GLB bounds.
- [ ] Free Drive can drive and reset after falling; Mission advances only in checkpoint order and awards the result once.
- [ ] Open World Race starts the countdown, records laps/checkpoints in order, spawns AI, and shows the result panel.
- [ ] MainMenu → Garage → existing Quick Race/Campaign/Time Trial/Endless still work after the importer replaces car prefabs.
- [ ] Profile the roughly 0.8–2.6M-triangle city assets on the target device before enabling a mobile build.

## 6. Remaining complete-game work

- Continuous Manhattan + Los Angeles + Miami map with highways and district/block streaming.
- City traffic-set lane following and signals.
- Authored multi-mission progression, minimap markers and final lighting/LOD/mobile tuning.
- Full 195-entry acquisition verification, including the deferred Quaternius pack issue.

Vinish assets are **CC BY 4.0** with attribution; city data also requires the USGS/Census credits in `Assets/ThirdParty/CREDITS.md`. Quaternius assets are **CC0** when properly acquired.
