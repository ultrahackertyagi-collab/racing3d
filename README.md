# Velocity Rush

**Mobile 3D car racing** (Unity 2022.3 LTS + URP) — Android (and iOS-ready).

## Full feature list

- **Main menu** — Play, Modes, Garage, Settings, Quit  
- **Garage** — 6 unlockable cars, coin unlocks, **Engine / Handling / Nitro upgrades**  
- **Campaign** — 10 levels, stars, rewards  
- **Quick Race** — AI opponents, grid start, position  
- **Time Trial** — best times  
- **Endless** — modular streamed track, coins, nitro/repair pickups, obstacles, difficulty  
- **Driving** — WheelColliders, suspension, nitro, handbrake, reverse, damage  
- **Controls** — on-screen wheel / tilt / buttons (+ keyboard in Editor)  
- **Polish** — URP, bloom, time-of-day/weather, slow-mo jumps & near-miss, camera chase/cinematic, UI animation  
- **Audio** — engine + music hooks  
- **Progression** — coins, saves, local leaderboards  

## Repo-model content

The Unity project is at the **repository root**. Binary models are stored directly
in Git under `Assets/ThirdParty/`; verify their GLB headers, then open this root
folder in Unity **2022.3.62f1** and choose **Velocity Rush → Import Repo Models &
Create Game**. Binary car models and all three full-city GLBs are required; do not
substitute primitive cars or another city.

## Build APK (GitHub Actions)

See **[Docs/GITHUB_APK_BUILD.md](Docs/GITHUB_APK_BUILD.md)**.

1. Activate an eligible Unity license in Unity Hub and obtain `Unity_lic.ulf`.
2. Under repository **Settings → Secrets and variables → Actions**, add
   `UNITY_LICENSE`, `UNITY_EMAIL`, and `UNITY_PASSWORD` (`UNITY_SERIAL` is optional).
3. Open **Actions → Android build → Run workflow** on `main`.
4. After a successful build, download the **velocity-rush-android** artifact.

```bash
adb install -r VelocityRush.apk
```

## Docs

| Doc | Topic |
|-----|--------|
| [Docs/SETUP.md](Docs/SETUP.md) | Local Unity setup |
| [Docs/GITHUB_APK_BUILD.md](Docs/GITHUB_APK_BUILD.md) | CI APK |
| [Docs/CAR_CONTROLLER.md](Docs/CAR_CONTROLLER.md) | Driving |
| [Docs/TRACK_SYSTEMS.md](Docs/TRACK_SYSTEMS.md) | Tracks / endless |
| [Docs/MOBILE_SETTINGS.md](Docs/MOBILE_SETTINGS.md) | Mobile URP |
| [Docs/MOBILE_POLISH.md](Docs/MOBILE_POLISH.md) | FX / graphics |
