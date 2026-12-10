# Phoenix A

A black hole system for KSP 1.12.5, built on the proportions of Phoenix A at 1:10 scale.

## Install
1. Install the required mods below, following each one's own instructions.
2. Copy this `PhoenixA` folder into your game's `GameData` folder, giving `GameData/PhoenixA/`.
3. Start the game. The first load takes longer while planet and sky caches are built.

When updating, delete the old `GameData/PhoenixA` first.

**Required**
- [Kopernicus](https://github.com/Kopernicus/Kopernicus/releases/latest), which itself needs
  [ModuleManager](https://github.com/sarbian/ModuleManager/releases),
  [HarmonyKSP](https://github.com/KSPModdingLibs/HarmonyKSP/releases),
  [ModularFlightIntegrator](https://ksp.sarbian.com/jenkins/job/ModularFlightIntegrator/) and
  [KSPTextureLoader](https://github.com/Phantomical/KSPTextureLoader/releases)
- [Kopernicus Expansion Continued-er](https://spacedock.info/mod/3357) (the wormhole gates)
- [Singularity](https://spacedock.info/mod/2420/Singularity) (gravitational lensing)

**Highly recommended**
- [ScaledDecorator](https://spacedock.info/mod/3917/ScaledDecorator): particle jets and dust
- [StellarEffects](https://github.com/KerbalMissile/StellarEffects/releases): a ray-traced disk, nebulae and more
- [Scatterer](https://spacedock.info/mod/141/Scatterer), with a config pack such as StockScattererConfigs: skies and a sea
- [Parallax Continued](https://github.com/Gameslinx/Parallax-Continued/releases), which needs
  [KSPBurst](https://github.com/KSPModdingLibs/KSPBurst/releases) and the texture packs its instructions list:
  close-up terrain
- [blackrack's volumetric clouds](https://www.patreon.com/blackrack) (paid): 3D clouds, drifting storms and lightning.
  The free [EVE Redux](https://github.com/LGhassen/EnvironmentalVisualEnhancements/releases) gives only flat clouds
  on Nidelle and Cinerath

## Seeing it
The surest places are the tracking station and orbit. From Kerbin it is in the southern sky: a bright core with
diffraction spikes, two jets about 19 degrees long shading from blue-white to violet, a faint galaxy glow, and the
nucleus stars as a small cluster round the core. By day it is dimmed to about a third, at night it is full strength.

## Getting there
The **Phoenix A Gate** orbits Kerbin at 65,000 km. Pass within about 30 km of it, slowly.
Your speed relative to the gate carries over to the other side.

| Gate | Leads to |
|---|---|
| Phoenix A Gate (Kerbin) | Ignavar |
| Ignavar Home Gate | Kerbin |
| Ignavar Tour Gate | Calivarn |
| Calivarn Gate | Cinerath |
| Cinerath Gate | Vigilorn |
| Vigilorn Gate | Ignavar |

To look around without flying: Alt+F12, Cheats, Set Orbit, and pick a body.
With CommNet switched on, probes have no signal out there; use crew.

## Worlds
| World | What it is |
|---|---|
| Calivarn | scorched basalt with glowing fissures (innermost) |
| Ignavar | crimson gas giant |
| - Scorvik | sulfur volcano moon |
| - Nidelle | ocean moon with breathable air |
| - Gelumbra | cracked ice moon |
| Cinerath | ash desert with a great rift |
| Vigilorn | frozen outer world (outermost) |

## Stars of the nucleus
21 stars, modelled on what is seen around real supermassive black holes. From the planets they show
as coloured glints; the stretched orbits are for map view and the tracking station. They move as
slowly as real ones: the quickest takes about 1,500 Kerbin years per orbit. There are no gates to
them; use Set Orbit to visit.

| Stars | What they are | Orbits |
|---|---|---|
| PXA-S1 to S5 | young blue "S-stars" | very stretched (up to 0.985), every angle |
| PXA-D1 to D4 | O-type and Wolf-Rayet stars | one tilted young disk, mildly stretched |
| PXA-E1, E1b | a tight eclipsing pair | in the young disk |
| PXA-V1 | luminous blue variable | its own angle |
| PXA-R1 to R3 | old orange and red giants | far out, random |
| PXA-M1 | red supergiant | far out |
| PXA-G1 | dust-wrapped object, drawn out as it dives | very stretched |
| PXA-P1 | magnetar, flashes every 3.76 s | stretched |
| PXA-W1 | white dwarf | stretched |
| PXA-X1, X1b | small black hole feeding on a star | stretched |

## Worlds of the stars
Six stars have worlds (15 planets and moons, and one comet). Each star lights its own, so they are lit like Kerbin is, though
the black hole's glow also reaches this far. Use Set Orbit to visit; there are no gates.

| Star | World | What it is |
|---|---|---|
| PXA-R1 (old orange giant) | Veshtal | melted, tidally locked world of lava rivers |
| | Ormune | dune seas, salt pans and red mesas |
| | Quillara | teal and cream giant with violet storms |
| | - Dreval | grey cratered moon of Quillara |
| PXA-R2 (red giant) | Thalquen | ice shell broken into blocks |
| | Brevane | pale blue ice giant |
| PXA-R3 (swollen red star) | Cindrel | soot-black world with tar pools and frost craters |
| | Marwake | terraced rust-red mesas and canyons |
| PXA-S5 (cool S-star) | Ixmeru | tidally heated world with yellow-white lava |
| | Sorvaine | blue-white ice world on a stretched orbit |
| PXA-W1 (white dwarf) | Aldwen | violet giant that survived its star's death |
| | Tolvane | dark, cratered ember |
| | Skeldrin | a comet on a long path, boiling off a blue tail |
| PXA-P1 (magnetar) | Nemmuth, Isarqe, Wyndrel | three small worlds, as around a real pulsar |

## With Stellar Effects installed
`Configs/StellarEffects.cfg` loads only if that mod is present. It adds:
- a raymarched disk for Phoenix A, with the far side of the disk bent over and under the hole (background stars are
  not bent). The plugin's stand-in disk and dust sparks switch off. Its jets stay, and replace Stellar Effects' own.
  PXA-X1 gets a small black hole, with short jets drawn by the plugin;
- spinning beams and a magnetic field for the magnetar PXA-P1 (one turn in 3.76 s);
- nebulae round PXA-V1 (two lobes), PXA-W1 (a ring holding its worlds) and PXA-G1 (a dust cocoon);
- boiling-off tails on Ixmeru and the comet Skeldrin, and aurorae on Quillara and Aldwen.

## With Scatterer and volumetric clouds installed
Six worlds have air: Ignavar, Quillara, Brevane, Aldwen, Cinerath and Nidelle.
- **Scatterer** (`Configs/Scatterer.cfg`): a sky and glowing limb for each, lit by that world's own star, a sea on
  Nidelle and eclipses from the moons. It needs a Scatterer config pack, such as StockScattererConfigs. The first load
  after installing takes longer while Scatterer works out the new skies.
- **EVE** (`Configs/Clouds.cfg`): broken weather over Nidelle, a thin ice haze over Cinerath, a deep banded deck on
  each giant, and eclipse shadows. On the giants the cloud drifts in jets, swirls round the great storms and flashes
  with (silent) lightning, most of all in those storms. The volumetric clouds need blackrack's volumetric EVE; the
  free EVE draws only the flat layers of Nidelle and Cinerath. The giants' decks show only in flight, from 3,200 km
  up on Aldwen to 7,800 km on Quillara: from the map and the tracking station you see the planet's own bands.

## With Parallax Continued installed
All 19 worlds with ground get close-up terrain (`Configs/Parallax.cfg`): textured, bumpy rock, dust, sand, gravel, ice,
snow, soil, lava crust or soot, laid by height and slope and coloured by each world's own map. The textures are the
pack's own (about 40 MB). Terrain only: no rocks or plants.

## The jets
Beyond the hole the jets flare out and then narrow to a cone, the one coming towards you is brighter than the one
going away, their walls shine more than their middle and are full of twisting wisps, a knotted spine runs down the
middle, patchy magnetic threads wind round them, blobs fly outwards past fixed shock spots, and gas flows back round
the torn, filamented lobes. Looking straight down a jet it becomes a soft glow running out to its lobe.

With Stellar Effects, leave "jets" off for Phoenix A and PXA-X1 in its window: switched on, it draws a second jet over
these. Its disk is painted late, so the plugin draws the jet on your side of the disk after it, and the other before.

## Coronas and lens flares
Every star in the nucleus has an animated corona of its own, by its kind and its name: long fine streamers on the
hot stars, a spiral wind on the Wolf-Rayets, shells thrown off by the luminous blue variable, loops and slow plumes
on the red giants, rings with each flash of the magnetar, a tight crown on the white dwarf. The two black holes
carry a flickering knot of hot gas over and under their disks. Come close to a bright one and it flares in the
lens (starburst, streak, ghost images, a faint rainbow ring); the rays and ring fade away once you are close enough to
see its face. Planets and moons in the way hide it. Kerbol is untouched.
`coronaBrightness` and `flareBrightness` in `Configs/Sky.cfg` set their strength; 0 turns either off.

## The wider sky, and the giants
Inside the nucleus the sky is crowded with stars, thickening towards the black hole (they are too many to be
bodies: points you cannot fly to). From Kerbin the host galaxy shows its star clouds, dust lanes, globular clusters
and neighbouring galaxies. The four gas giants have curling bands, eddies and polar storms; Ignavar and Brevane have
rings (looks only: you can fly through them). Polar ice on the rocky worlds has torn edges.
`fieldBrightness` and `galaxyBrightness` in `Configs/Sky.cfg` set the strength of the two skies.

## Kerbol from far away
Some sun flare packs keep Kerbol's flare at the same strength at any distance. The plugin fades it between 2e12 and
5e13 m from Kerbol, well beyond the outermost stock planet, and leaves a faint star. Turn this off with
`dimDistantKerbol = false` in `Configs/Sky.cfg`.

## Settings`Configs/Sky.cfg`: brightness of jets, lobes, galaxy, core and stars, and `standIn = auto|always|never`
(the simpler black hole drawn when the real one is too far away for the game's camera). `auto` leaves Phoenix A
to Stellar Effects when that is installed; if you switch off or remove Phoenix A's black hole in Stellar Effects' window, use `always`.

## If something odd shows up near the black hole
Press Ctrl+Shift+F10 (map view, tracking station, flight or space centre). Each press steps through:
everything, nothing, no stand-in black hole, no jets, no filaments, no stars, no Unity prefabs, no coronas or lens flares; a message names the
step and KSP.log gets a `[PhoenixSky]` line. If the odd shape is still there with "nothing", it is
drawn by the game or another mod, not this one.

## Removing it
Bring your craft home first, then delete `GameData/PhoenixA`.

## About
All textures, configs, names and code here are original; the textures are generated from noise.
Figures: black hole mass about 100 billion Suns (a model estimate), jet lobes 13 and 20 kpc,
central galaxy about 110 kpc across. Sources: https://en.wikipedia.org/wiki/Phoenix_Cluster and
https://arxiv.org/abs/2004.05724 . The planets are invented.
