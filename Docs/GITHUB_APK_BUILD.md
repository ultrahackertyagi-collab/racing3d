# Android CI build guide

The Unity project is now at the **repository root**: `Assets/`, `Packages/`,
`ProjectSettings/`, and the other project files are directly under this folder.
The active workflow is [`.github/workflows/android.yml`](../.github/workflows/android.yml).

## Project and model requirements

- Unity **2022.3.62f1** with Android Build Support.
- Binary car GLBs and all three full-city GLBs:
  `midtown-manhattan.glb`, `downtown-los-angeles.glb`, and `brickell-miami.glb`.
- Binary models are stored directly in Git under `Assets/ThirdParty/`; verify GLB headers before Unity import.
- The Android build fails instead of substituting primitive cars or another city
  when required models or scenes are missing.

See [REPO_MODEL_GAME.md](REPO_MODEL_GAME.md) for model import and Play Mode checks.

## Unity license secrets

Use an eligible Unity license. Unity Personal can be free for eligible users;
a paid Pro/Enterprise plan may be required by Unity's revenue, funding, platform,
or build-server terms. GameCI supports Personal and Professional activation.

In Unity Hub, activate the license and locate `Unity_lic.ulf`. Then open repository
**Settings → Secrets and variables → Actions** and add:

| Secret | Value |
| --- | --- |
| `UNITY_LICENSE` | Entire contents of `Unity_lic.ulf` |
| `UNITY_EMAIL` | Unity account email |
| `UNITY_PASSWORD` | Unity account password |
| `UNITY_SERIAL` | Optional serial for a Professional license |

Do not paste license files, passwords, or other credentials into chat or source files.
Activation reference: https://game.ci/docs/github/activation

## Run the APK build

1. Open **Actions → Android build → Run workflow** and select `main`.
2. The workflow checks out the repository, verifies direct-Git GLB payloads,
   and builds with `projectPath: .`.
3. After a successful Unity build, download the **`velocity-rush-android`** artifact.
   The APK is uploaded from `build/Android/`.

The previous nested workflow is preserved as
`.github/workflows/android-nested-legacy.yml.disabled`; it is not an active workflow.

## Local/VM build command

From the repository root on a machine with Unity and an activated license:

```bash
cd /home/ubuntu/racing3d
export UNITY_BIN=/opt/unity/Editor/Unity  # adjust to the actual installation

"$UNITY_BIN" -batchmode -nographics -quit \
  -projectPath "$PWD" \
  -executeMethod VelocityRush.EditorTools.AndroidBuild.Build \
  -buildPath "$PWD/build/Android/VelocityRush.apk" \
  -logFile -

ls -lh "$PWD/build/Android/VelocityRush.apk"
```

A workflow definition or a successful static check is not proof of Unity
compilation, Play Mode validity, or APK generation; those require an actual run.
