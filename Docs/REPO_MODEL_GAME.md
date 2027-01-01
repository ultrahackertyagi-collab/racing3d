# Repo models → playable Unity prototype

## Current status (2026-12-30)

This pass adds code for using the repository's own Vinish car and city models:

- `Velocity Rush → Import Repo Models & Create Game` imports supported binary models and creates model-based car prefabs.
- Manhattan, Los Angeles and Miami definitions are generated from the three full-city GLBs.
- The existing `CarController`, input, chase camera, HUD, `RaceManager`, `WaypointCircuit` and AI cars are reused.
- The main menu has **OPEN WORLD → Free Drive / Mission / Open World Race** for a selected city.

**This is not yet a validated release build.** The Arena sandbox has no Unity
Editor, so Unity compilation and Play Mode validation have not been performed.
The uploaded model collection is stored directly in Git under `Assets/ThirdParty/`;
run the importer on a machine with Unity and perform the Play Mode checks below.

The current open-world scene loads **one selected city at a time**. Stitching all three cities into one continuous map, district/block streaming, traffic AI and the complete mission campaign are still future work. The Quaternius complete-pack/hairstyle issue remains deferred as requested; this pass does not claim those 20 hairstyles were acquired.

## 1. Direct commands on the Oracle VM (no workflow)

Run these in the VM terminal, not in GitHub Actions:

```bash
cd /home/ubuntu/racing3d

# Models are stored directly in Git; no LFS materialization is required.
git fetch origin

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

The earlier VM report was **169 direct GLBs OK, 0 failed**, but that is not proof of Unity validity or of all 195 catalog entries. Check the report and the binary check above. A missing or non-binary GLB must be replaced with the actual binary before Unity import; do not rename a pointer to `.glb` and import it.

## 2. Generate the game content in Unity

1. Open the repository root with **Unity 2022.3.62f1 LTS**. Let Package Manager resolve URP 14.0.11 and glTFast 6.13.0.
2. Set **Edit → Project Settings → Player → Other Settings → Active Input Handling = Both** if Unity asks for it.
3. Wait until all C# scripts compile without errors.
4. Choose **Velocity Rush → Import Repo Models & Create Game**.
   - The command first creates the existing prototype/menu/race systems.
   - It validates GLB/FBX headers, imports the car models and the three required full-city GLBs under `Assets/ThirdParty`, and creates car/city prefabs under `Assets/Resources/Models`. Unrelated mining, parts, and deferred character assets are not imported by this game.
   - It creates `Assets/Resources/Data/OpenWorld` definitions and `Assets/Scenes/OpenWorld.unity`, then adds that scene to Build Settings.
   - Re-run this command after changing the importer or wheel/collider setup. Generated car/city prefabs and collision mesh assets are refreshed; existing scene creation uses the overwrite guard, so inspect the active scene and regenerated prefabs before playing.
   - If binary cars or any of the three full-city GLBs are absent, it stops with an error instead of silently generating a primitive replacement or substituting another city.
5. Open `Assets/Scenes/MainMenu.unity`, press **Play**, then choose **OPEN WORLD**, a city, and one of **FREE DRIVE**, **MISSION**, or **OPEN WORLD RACE**.

The city importer uses the actual ground/road mesh geometry instead of solid ground bounding boxes. During import it creates collider-only meshes for each surface submesh and saves them as native mesh assets referenced by the city prefab; the visual hierarchy and authored transforms are preserved. Asphalt/paint and recognized structural bridge deck materials are placed on `Track` for spawn/route raycasts. Sidewalks, lawns, curbs, plazas, railings and other ground submeshes remain physical support on their own layers, while water submeshes have no collider. A mixed-material glTF renderer is therefore never assigned `Track` as a whole. Vinish `Street_*` furniture is not treated as a road. Re-run the importer after changing this setup so existing city prefabs are regenerated; an older mixed-material prefab is rejected for regeneration instead of being guessed at. A failed city regeneration removes the old generated prefab so the runtime Resources fallback cannot reload stale art. Imported-art sessions do **not** silently add a flat floor when their road colliders are invalid. Each city resolves only its canonical prefab under `Resources/Models/Cities`; stale serialized cityModel references and other-city assets are not trusted. A missing city model stops Open World startup with an error; only an explicitly selected primitive gameplay surface uses the old gameplay floor and road strips.

Spawn and route heights come from Unity physics hits on those colliders. Mission and race hints are connected through a sampled road graph; if the authored hints are disconnected, the manager uses a road-connected cycle and logs a warning. It does not subtract a probe height or apply a city-wide height offset. Raycasts start above the complete imported renderer bounds so tall buildings cannot be skipped. A named `Track` layer is required; missing layers or missing/invalid generated collision references are errors, not reasons to substitute a primitive floor. Keep exactly 32 layer slots and Unity's built-in `Water` (4) and `UI` (5) positions; `Player` is a built-in tag and must not be duplicated in the custom tag list. Existing authored spawn, route and gameplay settings are preserved when the importer refreshes a city definition.

Generated prefabs, scenes and data are local Unity products. Do not commit them
accidentally; source model binaries are intentionally tracked directly under
`Assets/ThirdParty/`, and source credits and the reproducible importer remain in Git.

## 3. Android APK build on the Oracle VM

After the model import and Play Mode checks, use Unity **2022.3.62f1** with Android Build Support and an activated Unity license. Set `UNITY_BIN` to the Unity executable on the VM (the path below is only an example):

```bash
cd /home/ubuntu/racing3d
export UNITY_BIN=/opt/unity/Editor/Unity  # adjust to the actual VM installation

"$UNITY_BIN" -batchmode -nographics -quit \
  -projectPath "$PWD" \
  -executeMethod VelocityRush.EditorTools.AndroidBuild.Build \
  -buildPath "$PWD/build/Android/VelocityRush.apk" \
  -logFile -

ls -lh "$PWD/build/Android/VelocityRush.apk"
```

`AndroidBuild.Build` preserves existing generated/model-based scenes. On a fresh clone it runs the repo-model importer when the binary core models are present; if required models or scenes are missing, it fails instead of substituting a primitive prototype. A successful APK still requires the actual Unity/Android build and device validation.

## 4. GitHub Actions Android build

After this branch is merged to `main`, the root `.github/workflows/android.yml`
runs on pushes to `main` and can also be dispatched manually. It verifies
direct-Git GLB payloads and builds the Unity project from the repository root with Unity
2022.3.62f1, and uploads the `velocity-rush-android` artifact. Configure `UNITY_LICENSE`,
`UNITY_EMAIL`, `UNITY_PASSWORD`, and optionally `UNITY_SERIAL` as repository
Actions secrets before running it. Credentials should only be stored in the
repository's secret settings, never in chat or source files.

## 5. Required Play Mode validation

Use the already-open Unity **2022.3.62f1** editor for these checks. After the importer finishes and scripts compile, start the desired city/mode in Play Mode. From **Velocity Rush → Validate Open World (current Play Mode city)**, the editor-launched runner checks real wheel contacts for the player and every spawned AI car, applies input through the existing `InputManager`, drives the player, invokes the manager's reset path, and raycasts every Mission/Race route point against `Track` colliders. Repeat for Manhattan, Los Angeles and Miami, and run both Free Drive and a route mode. The runner also rejects primitive/stale city instances and requires enabled renderers under `RepoCityVisual`; a physics-only PASS is not sufficient. It reports failures in the Console, but visual inspection is still required.

- [ ] Console has no script/import errors; the selected car is the imported repo model, not the primitive prototype.
- [ ] Car forward direction matches `CarController` local +Z. If it drives backward, correct the imported visual yaw and wheel positions before tuning physics.
- [ ] Four wheels touch the road, steering/nitro/brake work, and AI cars follow the route without falling through the map.
- [ ] Player and every AI grid slot start at road height in Manhattan, Los Angeles and Miami; falling and resetting returns the player to the same surface pose without a second height offset.
- [ ] Each city loads its own full-city model. Missing models stop startup with an error; no other city or primitive floor is silently substituted.
- [ ] City/road colliders keep the car on the drivable surface. Asphalt is routable, sidewalks/railings/water are not mistaken for road, and approximate building box colliders are only a starting point; tune them for the actual GLB bounds.
- [ ] Every generated collision mesh survives a prefab reload with a non-null asset reference; no imported-art session silently receives a primitive floor.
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
