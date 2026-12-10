# Phoenix A ScaledDecorator kit

Builds two particle prefabs (`PhoenixA_Jets`: streaming knots in both jets, `PhoenixA_Dust`: sparks orbiting in
the disk plane) in Unity, packs them into one AssetBundle and installs it so the ScaledDecorator mod loads it.
Everything is generated from code in `Assets/Editor/PhoenixBundleBuilder.cs`; no art is taken from any other mod.

**Status: built 2026-12-09, not yet seen in game.** Unity 2019.4.18f1 compiled the editor script with no errors and
wrote `phoenixa.unity3d` (20 KB, header `2019.4.18f1`, contains `PhoenixA_Jets` and `PhoenixA_Dust`, no scripts in it).
The ScaledDecorator DLL loads it with `AssetBundle.LoadFromFile` + `LoadAsset`, which matches. The look in game is untested.
The script waits on the editor process only: `Start-Process -Wait` also waits for Unity's licensing helpers and hangs.

## What you need
- **Unity 2019.4.18f1**, exactly. KSP 1.12.5 runs on it; a bundle built with another version can fail to load or
  crash the game. Installer: `UnitySetup64-2019.4.18f1.exe` (from https://unity.com/releases/editor/whats-new/2019.4.18f1).
- Unity signed in and licensed once (the free Personal licence is enough): start the editor or Unity Hub and log in.
- The ScaledDecorator mod installed in GameData (it is).

## Build
```powershell
.\unity\build-bundles.ps1
```
It finds Unity in `C:\Program Files\Unity\Hub\Editor\2019.4.18f1\` or `C:\Program Files\Unity\Editor\`
(otherwise pass `-Unity <path to Unity.exe>`), builds the bundle, and only if that works copies
`phoenixa.unity3d` and two ScaledDecorator configs into `GameData\PhoenixA\ScaledDecorator\`. A failed build
leaves GameData untouched; the log is `unity\build.log`.

You can also open the `unity` folder in the editor and use the menu **Phoenix A > Build bundle**.

## What the build checks
`build-bundles.ps1` reads the jet sizes from `Configs\Sky.cfg` and passes them to Unity. Before the bundle is
written, `PhoenixBundleBuilder.Verify` simulates both prefabs in the editor and fails the build unless the knots lie on
the plugin's jets (centre line and width), reach the jets' full length, spread evenly in brightness, and the dust is a
thin disk 4 to 40 horizon radii out. The numbers it found are in `build.log` (`[PhoenixBundleBuilder] ...`).
If the jets look too bright or too faint in game, the tuning knob is `Brightness` in `PhoenixBundleBuilder.cs`.

## How it shows up
ScaledDecorator parents each prefab under Phoenix A's scaled body, which is about 8e11 scaled units from
the camera: far outside the 1e9 the game draws. So the PhoenixSky plugin finds the objects named `PhoenixA_Jets` and `PhoenixA_Dust` there (exact names, `SkyMath.DecoratorPrefabs`: a new prefab must be added to that list) and,
every frame, moves them in front of the camera at the size and direction they would have at the sky's drawn
distance (`DecoratorAnchor.cs`). Authoring convention: **1 unit = 1 horizon radius, +Y along the north jet, +X
sideways, the disk plane is XZ.**

In `Sky.cfg`, `decorator = never` turns the prefabs off; Ctrl+Shift+F10 in game has a step "no Unity prefabs".
The log line `[PhoenixSky] found N ScaledDecorator prefab(s)` shows they were found.

## Removing it
Delete `GameData\PhoenixA\ScaledDecorator`.
