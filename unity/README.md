# Phoenix A ScaledDecorator kit

Builds two particle prefabs (`PhoenixA_Jets`: streaming knots in both jets, `PhoenixA_Dust`: sparks orbiting in
the disk plane) in Unity, packs them into one AssetBundle and installs it so the ScaledDecorator mod loads it.
Everything is generated from code in `Assets/Editor/PhoenixBundleBuilder.cs`; no art is taken from any other mod.

**The jets prefab is kept switched off in game.** From the worlds its particles all piled up at the jets' far ends, and
Unity does not draw particles moved from a plugin at the right size, so the plugin draws the jet knots itself
(`src/plugin/JetKnots.cs`; see "The knots along the jets" in `docs/design.md`). Only the dust prefab shows.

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

## The star shader
`Assets/Shaders/PhoenixStar.shader` draws a star's face and corona per pixel. A compiled shader works on one system
only, so there is a bundle for each: `GameData\PhoenixA\Shaders\phoenixa-stars-{windows,macosx,linux}.shaderbundle`.
```powershell
.\unity\build-stars.ps1
```
```powershell
.\unity\build-stars.ps1 -Picture stars.png -Poses 'yellow:Yul:10:3','red:Rho:12:45:0.9'
```
The first builds and installs the bundles, the second only draws pictures (`kind:name:seconds:radiiAway[:flare]`)
with the shader and the plugin's own code, so it can be looked at without the game. **Building the macOS and Linux
bundles needs that Unity's "Mac Build Support" and "Linux Build Support"**; without them they are skipped, and any
older bundle for them is left in place, so build on a Unity that has both after changing the shader. The pack ships all
three (the tests ask for them), and the plugin loads the one for the system it runs on. Where there is none, or it
cannot run, the plugin draws the stars with its own geometry (`SkySurface`, `SkyActivity`, `SkyCorona`).

The shader has not been seen in game yet, on any system. If it looks wrong there, set `starShaders = false` in
`Configs\Sky.cfg`.
