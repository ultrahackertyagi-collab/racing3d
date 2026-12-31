# Velocity Rush visual systems

This branch adds reusable URP visual systems for the Open World, race tracks, garage, and menu scenes. The existing Open World recovery edits and imported binary GLB assets are intentionally left intact.

## Editor commands

In Unity, open **Velocity Rush** in the menu bar:

- **Apply Visual Features To Open Scene** creates the shared materials, wind controller, atmosphere skybox, water prefab, and URP post-processing setup, then applies splat materials to generated terrain/road surfaces.
- **Apply Visual Features To All Scenes** repeats that setup for every `.unity` file below `Assets/Scenes` and restores the originally open scene.
- **Create Poisson Scatter Region** creates an authoring region. Assign an existing environment prop or vegetation prefab to its `PoissonScatter` component; the component never substitutes primitive vegetation.

The project bootstrapper calls the same visual setup when it generates a scene. Imported city geometry and approved car GLBs are not replaced by this editor code.

## Noise and wind

- `PerlinNoiseUtility` provides deterministic 2D Perlin/fBm sampling for C# placement and masks.
- `VelocityRushNoise.hlsl` provides shared 2D/3D gradient Perlin noise and FBM helpers.
- `WindController` publishes shared wind direction, strength, speed, turbulence, scale, and height uniforms.
- `VelocityRush/Wind` is a cutout foliage shader. The scene setup assigns `M_Wind_Foliage.mat` to recognized single-material foliage renderers while preserving their base map/color through `WindFoliageController`; other foliage can be assigned manually. Tune the wind controller rather than animating individual transforms.

## Splat mapping

`VelocityRush/SplatMapping` blends four terrain/road layers. Use either the procedural noise weights or an authored RGBA splat mask, and optionally four tiling textures with a per-layer texture mask. Existing base textures are preserved on layer 0 during scene setup. `SplatMappingController` applies values with a `MaterialPropertyBlock`, avoiding a material instance for every renderer.

Terrain and road materials are separate so their default colors and tiling can be tuned independently. Imported city materials should be authored separately if they need a custom splat mask.

## Water and atmosphere

- `VelocityRush/Water` is a transparent animated water surface with depth color, fresnel reflection, specular highlight, and foam variation. `PF_WaterSurface.prefab` is created by the editor setup; coast/harbor scenes receive an instance when that setup runs.
- `VelocityRush/AtmosphericScattering` is a lightweight analytic sky approximation with Rayleigh/Mie-style terms and a sun disk. `TimeOfDayWeatherController` drives its sun direction, colors, exposure, and rain-related scattering when the generated sky material is in use.

These are reusable approximations, not a physically based atmospheric simulation or planar reflection system.

## Wheel and suspension IK

`CarWheelIkController` runs after `CarController` and follows each `WheelCollider`'s world pose to its child named `Visual`. It does not replace or move the physics collider.

For cars with separate suspension geometry, add a `SuspensionLink` for each wheel in the inspector, or place named `Upper`, `Middle`, `End`, and optional `Pole` bones below that wheel (the `Suspension...` prefixes are also recognized). Manually assigned links are preserved.

1. Assign the wheel's `WheelCollider`.
2. Assign upper and middle bone transforms. Their local **Up** axes define the bone direction.
3. Assign the end-effector transform at the wheel target.
4. Optionally assign a pole transform to control the knee/elbow direction.

`TwoBoneIkSolver` clamps unreachable targets to the chain's reachable range. Assigning links is required for separate suspension bones; ordinary wheel visuals work with the automatic `Visual` child setup.

## Poisson Scatter

`PoissonScatter` uses deterministic Bridson disc sampling in an XZ region, Perlin density rejection, surface raycasts, slope rejection, and optional track-layer avoidance. It generates once at Start (or from **Scatter Now**) and only clears its generated root. When an environment prop/vegetation prefab is available, the all-scene setup creates or completes a region; roads, tracks, ramps, and landing surfaces are rejected by default. Otherwise use the manual region command below.

Before scattering in a new region:

1. Assign an existing art prefab.
2. Set the region center and size.
3. Set the surface layer mask and disable fallback surface placement if props must always be raycast onto geometry.
4. Use **Scatter Now** in Edit Mode to inspect the result, or enable **Generate On Start** for gameplay.

Scatter is intended for environment props/vegetation, not car wheels or character limbs.

## PBR and post-processing

Generated car and environment materials use **Universal Render Pipeline/Lit** where applicable. Car paint retains metallic, smoothness, clear-coat, probes, and nitro emission. The mobile volume uses URP **Motion Blur** with the existing Bloom and Color Adjustments starting values; no separate custom-PBR or additional post-effect option was selected.

## Validation

This sandbox does not contain a Unity executable or the user's generated PC scenes/logs. Static delimiter and whitespace checks can be run here, but Unity shader compilation, script compilation, Play Mode driving, and device performance still need validation in Unity. Profile the new effects before enabling them on mobile; see `Docs/MOBILE_POLISH.md`.
