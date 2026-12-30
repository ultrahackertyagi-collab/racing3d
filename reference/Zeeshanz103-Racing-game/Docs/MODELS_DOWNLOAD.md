# 3D Models — Complete Download & Import Guide

> The catalog covers all **12 supplied links / 195 entries**; it is a checklist,
> not proof that every binary is present locally. PR #3 is merged into `main`,
> but its GitHub files are LFS pointers until `git lfs pull` materializes them.
> The VM previously reported 169 direct Vinish GLBs downloaded; verify the actual
> files and the remaining Quaternius entries before calling the collection complete.
> The open-world plan is in `Docs/OPEN_WORLD.md`; the full per-model checklist is
> in `Docs/MODEL_INVENTORY.md`.
>
> Vinish.Dev models are **CC BY 4.0** (commercial use allowed with credit).
> Quaternius is **CC0**. Use the free Quaternius pack; paid Source/patron kits
> are not required.

## Direct Oracle VM download (current route)

Use direct commands in the Oracle VM terminal; do **not** use a GitHub Actions
workflow for this task. The VM already has the project at
`/home/ubuntu/racing3d/reference/Zeeshanz103-Racing-game`:

```bash
cd /home/ubuntu/racing3d
sudo apt-get update
sudo apt-get install -y git-lfs
git lfs install
git fetch origin
git lfs pull

cd reference/Zeeshanz103-Racing-game
python3 scripts/download_models.py --all --discover \
  --report model-report.json --allow-incomplete
```

`git lfs pull` is required when Git shows 132–133-byte `.glb` files: those are
LFS pointers, not models. The downloader report must be checked separately;
`--allow-incomplete` permits a partial report and does not mean the collection
is complete. Quaternius requires its official free **Standard** pack and is not
silently substituted with a paid Source kit. The complete-pack/hairstyle issue
is deferred for the current gameplay pass.

For Unity generation and validation, continue with
[REPO_MODEL_GAME.md](REPO_MODEL_GAME.md).

## ⚠️ Network limitation — verify binary files, not pointer files

The Arena sandbox cannot reach the Vinish/Quaternius model hosts or the signed
Git LFS download host. PR #3 is merged, but this workspace still has pointer
text rather than model binaries. Use the Oracle VM commands above; do not use
the old Actions artifact route.

```bash
cd /home/ubuntu/racing3d/reference/Zeeshanz103-Racing-game
python3 scripts/download_models.py --list
python3 scripts/download_models.py --all --discover \
  --report model-report.json --allow-incomplete
```

Optional subset/archive commands remain available on the VM:

```bash
python3 scripts/download_models.py --required
python3 scripts/download_models.py --all --archives
```

The script prints manual entries for packs whose pages do not expose a
verified direct file URL. A failed/best-effort GLB URL is also added to that
manual list; it is not silently treated as downloaded. Partial `.part` files
are removed and are never counted as complete downloads.

## Catalog coverage — not download verification

> The checkmarks below describe what each link/catalog contains, **not** a claim
> that the files are downloaded or Unity-valid on this machine. Use the binary
> check in [REPO_MODEL_GAME.md](REPO_MODEL_GAME.md) and `model-report.json`.

| # | Pack | Catalog contents | Gameplay relevance | Catalog scope |
|---|---|---|---|---|
| 1 | [Premium Modern Supercars](https://vinish.dev/free-3d-models/premium-modern-supercars) | 10 cars | Garage/player/rivals; LODs and animations included | 📋 **CATALOGED — all 10** |
| 2 | [Sports Cars](https://vinish.dev/free-3d-models/sports-cars) | 12 cars | Best gameplay car set | 📋 **CATALOGED — all 12** |
| 3 | [Supercars](https://vinish.dev/free-3d-models/supercars) | 9 cars | Garage/AI rivals | 📋 **CATALOGED — all 9** |
| 4 | [Premium Supercar Roadsters](https://vinish.dev/free-3d-models/premium-supercar-roadsters) | 14 cars | Optional variety | 📋 **CATALOGED — all 14** |
| 5 | [Premium Open Cars](https://vinish.dev/free-3d-models/premium-open-cars) | 10 cars | Optional vintage/open cars | 📋 **CATALOGED — all 10** |
| 6 | [Racing Game Worlds](https://vinish.dev/free-3d-models/racing-game-worlds) | **8 worlds × 6 models = 48** | Full scenes plus separate pieces for maps/activities | 📋 **CATALOGED — every world and piece** |
| 7 | [Garage & Fuel](https://vinish.dev/free-3d-models/premium-garage-and-fuel) | 10 machines | Garage/fuel-station props | 📋 **CATALOGED — all 10** |
| 8 | [Drive Parts](https://vinish.dev/free-3d-models/premium-drive-parts) | 10 parts | Workshop/educational use; not core driving visuals | 📋 **CATALOGED — all 10** |
| 9 | [Car Engines](https://vinish.dev/free-3d-models/premium-car-engines) | 10 engines | Workshop/educational use | 📋 **CATALOGED — all 10** |
| 10 | [Mining Giants](https://vinish.dev/free-3d-models/premium-mining-giants) | 10 machines | Construction/mining props; not core racing | 📋 **CATALOGED — all 10** |
| 11 | [Real US Cities](https://vinish.dev/free-3d-models/real-us-cities) | **3 districts, 26 models** | Open-world map, landmarks and traffic sets | 📋 **CATALOGED — all 3 districts and every separate model** |
| 12 | [Quaternius Universal Base Characters](https://quaternius.com/packs/universalbasecharacters.html) | 6 base models + 20 hairstyle variants = **26 page entries** | Pedestrians/drivers; CC0 | 📋 **CATALOGED — complete free pack** |

**Catalog total: 195 entries — 169 Vinish + 26 Quaternius.** Full scenes and
separately listed pieces are counted separately; repeated nodes inside a full
scene are not counted as separate files. See
[`Docs/MODEL_INVENTORY.md`](MODEL_INVENTORY.md) for every name, source and
destination.

> **Size estimate (GLB download):** the Vinish models total approximately
> **648 MB** from the published per-model sizes. Adding the Quaternius Standard
> ZIP (approximately **58 MB**, listed on the [official itch.io download page](https://quaternius.itch.io/universal-base-characters/purchase))
> gives **about 706 MB / 0.71 GB**. Using `--archives` for Sports Cars and
> Supercars reduces the estimate to **about 673 MB / 0.67 GB**. Sizes are
> rounded; the Quaternius.com package can differ, so check its download dialog.
> OBJ/STL/glTF downloads in additional formats and unzipping need extra space.
> Do not commit all binaries to public GitHub. Downloaded model/archive files
> are git-ignored under `Assets/ThirdParty/`; use `git add -f` only for files
> you intentionally want to version. Keep license/credit files in git.

## Direct download links and manual packs

| Pack | Direct files published on the page |
|---|---|
| Sports Cars (12) | [Part 1 ZIP, 12.9 MB](https://vinish-models.pages.dev/sports-cars/sports-cars-part-1.zip) · [Part 2 ZIP, 12.9 MB](https://vinish-models.pages.dev/sports-cars/sports-cars-part-2.zip) · individual GLBs under `https://vinish-models.pages.dev/sports-cars/<model>.glb` |
| Supercars (9) | [Complete ZIP, 20.0 MB](https://vinish-models.pages.dev/supercars/supercars.zip) · individual GLBs under `https://vinish-models.pages.dev/supercars/<model>.glb` |
| Premium packs 1, 4, 5, 7, 8, 9, 10 | The downloader builds best-effort GLB URLs from the published slugs. If a URL returns 404, open the model in the page's 3D viewer and choose **Download → GLB**. |
| Racing Worlds (pack 6) | Manual: open each of the 8 world detail pages in `Docs/MODEL_INVENTORY.md`; download the full scene **and all 5 separate pieces** for each world. |
| Real US Cities (pack 11) | Manual: open the Manhattan, LA and Miami detail pages; download all **9 + 9 + 8** listed models, including full districts, landmarks/blocks and traffic sets. |
| Quaternius Characters (pack 12) | [Pack page](https://quaternius.com/packs/universalbasecharacters.html) → **Download** → choose the **complete free version**. It contains the 6 base models and 20 hairstyle variants; do not select only a subset. |

The Sports Cars/Supercars individual GLB links were exposed by their pages.
Premium-pack URLs are best-effort because the fetched page text exposed the
model slugs but not verified GLB links. The source page is always the fallback.

## How to import into Unity (GLB → game)

These are **GLB (binary glTF)**, not FBX. Unity needs the free **glTFast**
package:

1. Package Manager → add by name: `com.unity.cloud.gltfast` (already added to
   `Packages/manifest.json` in this repo).
2. Drag the `.glb` into the appropriate folder under
   `Assets/ThirdParty/Vinish/` or `Assets/ThirdParty/Quaternius/`.
3. For cars with multiple scenes, choose:
   - **Scene 0** = full detail → player car/Garage showcase.
   - **LOD1 / LOD2** scenes → AI rivals/distant cars.
   - **Collision** scene → reference only; the game uses `WheelCollider`s,
     not the imported collision mesh, for vehicle physics.
4. Build the drivable car prefab (keep physics, swap visual):
   - Root: `Rigidbody` + `CarController` + 4× `WheelCollider` (copy positions
     from the prototype car made by *Velocity Rush → Create Prototype Content*).
   - Child `Visual` → drag in the imported GLB car. `CarController` finds the
     child named `Visual` automatically.
   - Keep wheel node names (`Wheel_FL/FR/RL/RR`) as exported; the controller
     drives `WheelCollider.GetWorldPose()` onto the visual wheels.
5. Point the car at it: open `Assets/ScriptableObjects/Cars/<car>.asset` → set
   **Prefab** to your new prefab and tune `bodyColor`, `topSpeedKph`, `mass`, etc.
6. **FBX/OBJ instead?** Import the GLB in Blender (*File → Import → glTF 2.0*)
   and export the desired format. glTFast can import GLB directly.

### Open-world cities (pack 11) — every listed model

| City page | Full district | Buildings | Separate models in catalog |
|---|---|---|---|
| [Midtown Manhattan](https://vinish.dev/free-3d-models/real-us-cities/real-midtown-manhattan) | 1037 × 934 m, **24.8 MB**, 878k tris | 456 | 9 total: full district + 7 building/block models + traffic set |
| [Downtown Los Angeles](https://vinish.dev/free-3d-models/real-us-cities/real-downtown-los-angeles) | 996 × 937 m, **22.8 MB**, 815k tris | 327 | 9 total: full district + 7 building/block models + traffic set |
| [Brickell, Miami](https://vinish.dev/free-3d-models/real-us-cities/real-brickell-miami) | 773 × 713 m, **22.4 MB**, 876k tris | 229 | 8 total: full district + 6 building/block models + traffic set |

- Download all three districts into `Vinish/Cities/manhattan/`,
  `Vinish/Cities/los-angeles/`, and `Vinish/Cities/miami/`.
- Real streets/buildings use public USGS + Census survey data at real scale
  (metres).
- Each city has a separate **City Traffic Set**; Manhattan's is 6 vehicles,
  2,344 tris, 152 KB. LA and Miami list the same traffic-set stats.
- Individual buildings are light (about 1.4k–23k tris); the 800k+ total is the
  whole district in one file. Do not load a full district as one mesh on a
  phone—split/stream blocks, use occlusion culling and baked lighting.
- Credit must include map data, for example:
  `"Midtown Manhattan" by vinish.dev, CC BY 4.0. Map data: USGS 3D Elevation Program, US Census Bureau`.
  See `Assets/ThirdParty/CREDITS.md` for all three cities.

### Tracks / worlds (pack 6) — every listed model

There are **8 worlds**, each with one full scene and five separate pieces:
Off-Road Mud Course, Drift Docks, Ski Slope Resort, Stunt Park, City Skate Park,
Kart Track, Desert Rally Canyon, and Race Circuit with Pit Lane. The complete
48-model checklist is in `Docs/MODEL_INVENTORY.md`.

Racing-world GLBs are **whole scenes**, not `TrackPiece` prefabs. To use them
as maps:

- Import the world GLB, then re-add gameplay anchors the game needs:
  `WaypointCircuit` (AI route), checkpoint triggers, start-grid transforms,
  and a `TrackManager` in **Fixed Circuit** mode (see
  `Docs/TRACK_SYSTEMS.md`).
- For **Endless** mode, keep using modular `TrackPiece` prefabs
  (`Assets/Resources/Prefabs/TrackPieces/`) — swap only meshes/materials and
  keep `Entry`/`Exit` anchors, `AiWaypoints` and slots untouched.
- Bake lighting, add LODs, and profile on a low-end phone before shipping.

## Folder layout (where files go)

```
Assets/ThirdParty/
├── README.md            <- layout + git/size policy
├── CREDITS.md           <- CC BY 4.0 / CC0 attribution (REQUIRED)
├── Vinish/
│   ├── Cars/            <- packs 1–5, one folder per car pack
│   ├── Worlds/          <- pack 6, one folder per world (full scene + pieces)
│   ├── Cities/          <- pack 11: manhattan/, los-angeles/, miami/
│   ├── Garage/          <- pack 7
│   ├── Parts/           <- pack 8
│   ├── Engines/         <- pack 9
│   └── Mining/          <- pack 10
└── Quaternius/
    └── Characters/      <- pack 12 complete free pack
```

Keep each pack's `CREDITS.txt` (inside ZIPs) next to its files. The downloader
creates destination folders automatically. Empty `.gitkeep` folders are only
placeholders; they are not model downloads.

## Credits (CC BY 4.0 — must appear in game)

> "Flowing Red Supercar" by vinish.dev (https://vinish.dev/free-3d-models/), CC BY 4.0

Full credit list: see `Assets/ThirdParty/CREDITS.md`. Add the same lines to
the in-game Credits/About screen. If you recolour or edit a model, add
"recoloured"/"modified" after the credit line.
