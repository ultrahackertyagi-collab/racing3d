# Open World — plan and current prototype

> **Implementation status (2026-12-30):** the new importer/runtime code provides a single-city,
> model-based Free Drive / Mission / Open World Race prototype. It does **not** yet stitch all
> three cities, stream districts/blocks, or implement traffic AI. See
> [REPO_MODEL_GAME.md](REPO_MODEL_GAME.md) for the direct-VM commands and required Play Mode tests.
> The plan below remains the complete-game target, not a claim that those systems are finished.

> Team direction (confirmed): **open-world car racing — complete game**:
> free drive + traffic + missions + races, on **one very big map made of
> all 3 cities**. Model downloads: see `Docs/MODELS_DOWNLOAD.md`.

## The big map — all 3 cities stitched together

| District | Size | Buildings | Full GLB |
|---|---|---|---|
| Midtown Manhattan (NY) | 1037 × 934 m | 456 | 24.8 MB, 878k tris |
| Downtown Los Angeles | 996 × 937 m | 327 | 22.8 MB, 815k tris |
| Brickell, Miami | 773 × 713 m | 229 | 22.4 MB, 876k tris |
| **Combined map** | **~2.5 km² district footprint** | **1012** | **~70 MB, ~2.57M tris total** |

Each city GLB = one full district in a single file + separate
building/block files + a city traffic set. The highways add the connections
between the districts.

### How to stitch 3 cities into 1 big map

1. Place the 3 districts far enough apart in one scene so their coordinates
   never overlap. A compact starting layout is Manhattan at the origin, LA
   about +1500 m X away, and Miami about +3000 m X away; adjust after import
   using each district's actual bounds.
2. Connect the district edges with **highway roads** (simple road meshes +
   colliders). With that compact layout, the connectors are roughly 0.5–0.6 km
   each, but calculate the final length from the actual edges. Give each
   district a name sign / minimap label.
3. **Stream by district:** only the district the player is in (plus the
   highway) stays loaded; the other two unload. This is what makes
   2.57M tris playable on mobile — the phone never sees all of it at once.
4. Inside a district, stream by **city block** (150–250 m radius) using the
   separate building/block files — never the full-district GLB as one mesh.
5. Roads need **colliders** (GLBs are visual only): simple box/plane
   colliders for road surface + building walls. No MeshCollider-vs-MeshCollider.
6. Baked lightmaps + one directional light + occlusion culling (city =
   dense occluders, the one case where it helps).

> Total on disk ~70 MB is fine for an APK. The risk is *runtime* memory/FPS,
> which streaming solves. Profile on a low-end phone early.

## Complete game loop (all in one map)

| Activity | How it works | Reuses existing code |
|---|---|---|
| **Free Drive** | Ghumo, traffic se bacho, coins/nitro uthao, reset-to-road | `CarController`, `Collectible`, `PowerUpPickup`, `InputManager` |
| **Traffic** | City Traffic Set cars lane-follow, signal pe rukte hain | `AICarController` idea, new road-graph follower |
| **Missions** | Drive-to-marker: "X pe jao, time me", coins + stars | `Checkpoint`, `RaceManager` timer, `ProgressionService` |
| **Races** | City circuit race: grid + checkpoints + laps + AI rivals | `RaceManager`, `WaypointCircuit`, `AICarController` (as-is) |
| **Garage / Campaign** | 6 cars, upgrades, 10 levels (city routes) | `GarageController`, `CampaignLevelDefinition` (as-is) |
| **Side activities** | Drift docks / stunt park / off-road (pack 6) as separate scenes | `TrackManager` Fixed Circuit mode |

Modes in menu: **Free Roam · Missions · City Race · Campaign · Time Trial ·
Endless** (Endless stays as a bonus mode, unchanged).

## Where the game is today (gap analysis)

| System | Current | Open-world change |
|---|---|---|
| `GameMode` | Endless, Campaign, TimeTrial, QuickRace, FreeDrive, Mission, OpenWorldRace | Add continuous-map session/streaming behavior |
| `TrackManager` | Modular pieces / fixed circuit | Add district + block streaming |
| `OpenWorldManager` | Single-city prototype scene and basic modes | Add district loading, highways and block streaming |
| `RaceManager` | Grid, checkpoints, laps; runtime `Configure`/`Begin` support | Author city routes and validate city races |
| `AICarController` | Circuit waypoints | Add traffic lane-follower |
| `MinimapCameraController` | Top-down minimap | Add big-map + district labels + mission marker |

**Map-agnostic (no change needed):** `CarController`, Garage, Progression,
Input, Camera, Polish, Audio.

## New systems to build (in order)

1. **City scene** — import all 3 city GLBs, stitch + highways, split into
   blocks, add colliders, bake lighting, place spawns.
2. **Free Roam mode** — `GameMode.FreeRoam` + `OpenWorldManager` (spawn,
   streaming, reset-to-road, minimap).
3. **Traffic AI** — road-graph lane following with the Traffic Set.
4. **Missions** — drive-to-marker + timer + rewards (coins/stars).
5. **City Races** — checkpoints + laps + AI rivals on city routes.
6. **Minimap upgrade** — big map, 3 district labels, player arrow, marker.
7. **Side activities** — Racing Worlds scenes + Garage props + pedestrians
   (Quaternius is included in the complete collection but optional for gameplay).

## Model collection (complete 12 links)

The user requested **every model from all 12 links**, so the download scope is
the complete catalog, not only the gameplay subset:

- **195 catalog entries:** 169 Vinish models + 26 Quaternius page entries.
- **Gameplay core:** cars from packs 1 + 2 + 3, all 3 cities from pack 11,
  and Racing Worlds from pack 6.
- **Also included in the collection:** all roadster/open cars, garage props,
  drive parts, engines, mining machines, every world piece, every city landmark
  and traffic set, and the complete free Quaternius pack.
- See `Docs/MODEL_INVENTORY.md` for every model and
  `Docs/MODELS_DOWNLOAD.md` for import/license instructions. Gameplay relevance
  does not remove a model from the download list.

## Build steps

1. On your machine, run `python3 scripts/download_models.py --all` (or use
   `--required` only if you intentionally want the gameplay subset). The
   sandbox cannot download these binaries; see `Docs/MODELS_DOWNLOAD.md`.
2. Complete the manual entries printed by the script: all 8 Racing Worlds
   (full scenes + pieces), all 3 cities (full districts + separate models),
   and the complete free Quaternius pack. Use `Docs/MODEL_INVENTORY.md` as the
   checklist.
3. Import via glTFast, stitch districts + highways, split into blocks,
   add colliders, bake lighting.
4. Add Free Roam + Traffic + Missions + City Races (new scripts under
   `Assets/Scripts/OpenWorld/`).
5. Add CC BY 4.0 credits for every Vinish pack used (including all 3 cities)
   to the in-game Credits screen — see `Assets/ThirdParty/CREDITS.md`.
