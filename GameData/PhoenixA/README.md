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
- [ScaledDecorator](https://spacedock.info/mod/3917/ScaledDecorator): particle dust around the black hole
- [StellarEffects](https://github.com/KerbalMissile/StellarEffects/releases): a ray-traced disk, nebulae and more
- [Scatterer](https://spacedock.info/mod/141/Scatterer), with a config pack such as StockScattererConfigs: skies and a sea
- [Parallax Continued](https://github.com/Gameslinx/Parallax-Continued/releases), which needs
  [KSPBurst](https://github.com/KSPModdingLibs/KSPBurst/releases) and the texture packs its instructions list:
  close-up terrain
- [blackrack's volumetric clouds](https://www.patreon.com/blackrack) (paid): 3D clouds, drifting storms and lightning.
  The free [EVE Redux](https://github.com/LGhassen/EnvironmentalVisualEnhancements/releases) gives only flat clouds
  on the worlds with ground
- [Firefly](https://github.com/M1rageDev/Firefly/releases): reentry plasma in the colours of each world's air
- [Realistic Volumetric Aurorae](https://github.com/HereComesTheBoom69/KSP-Realistic-Volumetric-Aurorae/releases):
  auroras on the giants and living worlds
- [Galactic Disk](https://github.com/Chitak985/GalacticDisk): with it the black hole, its jets and the stars stay in view
  beside a wormhole; Singularity alone leaves out everything there that only glows

## Seeing it
The surest places are the tracking station and orbit. From Kerbin it is in the southern sky: a bright core with
diffraction spikes, two jets about 19 degrees long shading from blue-white to violet, a faint galaxy glow, and the
nucleus stars as a small cluster round the core. By day it is dimmed to about a third, at night it is full strength.

## Getting there
The **Phoenix A Gate** orbits Kerbin at 65,000 km. Pass within about 30 km of it, slowly.
Your speed relative to the gate carries over to the other side.

Each gate shows as a slowly beating point of its own colour from far off. Closer in, a rim of bent light frames the
view of the other side, with gas spiralling down into it and sparks falling after.

Every gate's name says where it leads. Career contracts never send you to one: there is nothing there to land on.

| Gate | Where it is |
|---|---|
| Phoenix A Gate (to Ignavar) | orbiting Kerbin |
| Ignavar Home Gate (to Kerbin) | orbiting Ignavar |
| Ignavar Tour Gate (to Calivarn) | orbiting Ignavar |
| Calivarn Gate (to Cinerath) | orbiting Calivarn |
| Cinerath Gate (to Vigilorn) | orbiting Cinerath |
| Vigilorn Gate (to Ignavar) | orbiting Vigilorn |

Seven more gates in Ignavar's sky open one-way roads. Six visit three stars each; the Silver road visits the worlds
closest to the black hole and the broken one inside its disk. Every road comes home:

| Gate at Ignavar | Road |
|---|---|
| Azure Gate (240,000 km) | A1, F1, F2, back to Ignavar |
| Gold Gate (280,000 km) | Y1, Y2, K1, back to Ignavar |
| Amber Gate (320,000 km) | K2, K3, C1, back to Ignavar |
| Crimson Gate (360,000 km) | M2, M3, M4, back to Ignavar |
| Jade Gate (400,000 km) | R1, R2, R3, back to Ignavar |
| Violet Gate (440,000 km) | S5, W1, P1, back to Ignavar |
| Silver Gate (480,000 km) | Vardusk, Thessryn, Ossuvar, Aubrin, Crevane, back to Ignavar |

Each star's gate orbits it between its worlds, so you arrive in orbit round that star.

**Wormhole Atlas.** The ring button on the toolbar (flight, map view and tracking station) lists every world. Pick one
to see which gates to fly into, in order; a click targets the first or shows it on the map. Away from home it also says
how far you are from the black hole and how much slower your clocks run.

**Signals.** Each gate mouth carries a relay as strong as an RA-100, and the two mouths of a gate are joined, so a probe
keeps its link home as long as it can reach a gate's relay or your own relay satellites. `Configs/Comms.cfg` switches
this off (`enabled = false`) or changes the strength. A mod that replaces CommNet keeps its own network instead.

To look around without flying: Alt+F12, Cheats, Set Orbit, and pick a body.

## Worlds round the black hole
From the innermost outwards. The first eight are reached by the Silver road, the others by the Ignavar Tour Gate.

| World | What it is |
|---|---|
| Crevane | inside the disk and coming apart: see below |
| - Rhasken | the biggest piece it has lost, a splinter 36 km across that you can land on |
| Vardusk | the bare iron core of a giant stripped by the black hole, one face always in the glare; the richest ore |
| Thessryn | a small world of rock and ice boiling away, trailing a long tail |
| Ossuvar | dark indigo giant torn open along its belts by glowing rifts |
| - Kovarre | olive-green ore moon of terraces and canyons |
| - Penumel | mauve cratered moon with long cliffs |
| Aubrin | **breathable** air, deep blue seas and violet forests under the accretion disk |
| Calivarn | scorched basalt with glowing fissures |
| Ignavar | crimson gas giant |
| - Scorvik | sulfur volcano moon |
| - Nidelle | ocean moon with breathable air |
| - Gelumbra | cracked ice moon |
| Cinerath | ash desert with a great rift |
| Vigilorn | frozen outer world (outermost) |

The six from Vardusk to Aubrin circle at about 100 to 200 horizon radii, well outside the disk. Science from all eight
inner worlds is worth half as much again. A kerbal can walk on any of them, though parts run hot in the glare. All have
ore to mine except the giant.

### Crevane
A planet that drifted into the accretion disk, 28 horizon radii from the black hole. The same side always faces the hole,
and that side is gone: you look down through a wound 100 km deep at the molten heart. Fifteen huge pieces of crust hang
beside it, forty more drift round the planet, and rocks, dust and glowing gas stream away to the hole and out behind.

- **Getting there**: the last stop of the Silver road before it goes home.
- **Heat**: nothing lives through the light inside the disk, but Crevane's cloud of rubble takes most of it. Within
  8,000 km of the planet it is about as hot as on Vardusk; from there to 30,000 km the shade thins out to nothing.
  Do not leave the cloud. (`shadeFull`, `shadeNone` and `shadeLeast` in `Configs/Sky.cfg`.)
- **Landing**: most of the ground lies 120 km above the zero altitude the game shows, because heights count from the
  bottom of the wound. Watch the radar altitude. There is no air.
- **On the ground** (with Parallax Continued): slabs with glowing seams, lava in the chasms and in the heart, glass where
  the melt splashed, stones that hang in the air, and spires split in two.
- **The lava is hot**: about 950 K. A kerbal lasts about six minutes on it, crafts hold. The rest of the ground is safe.
- **The pieces** cannot be landed on, except Rhasken: they fade as you come close, and you fly through them.
- **Tremors** shake the camera lightly now and then while you are landed. `tremors = 0` in `Configs/Sky.cfg` turns them off, and the
  game's own camera shake setting counts too.

## Stars of the nucleus
33 stars, modelled on what is seen around real supermassive black holes. Each has its own face when you are close
enough to see it: granules and spot groups on stars like the Sun, a few huge boiling cells on the giants, a clean
blazing disk on the hot ones, all darker and redder towards the edge, and slowly turning. From the planets the
distant ones show as coloured glints. Orbits are as slow as real ones.

Up close a face is alive. Fine granules boil across the stars like the Sun, great soft cells glow and sink on the
giants, light spills over the edge, and on the cooler stars a red fringe of small jets flickers there. Spots have a
dark heart and a paler streaked border, with a fan of fine glowing arcs from one to the other; arches, low walls and
leaning pillars of gas stand at the edge, and now and then a flare blazes up and dies away. The Wolf-Rayets and the
luminous blue variable are wrapped in thick wind and have no sharp edge, and stars that spin fast are wider at the
waist. The magnetar shows the loops of its field turning with it and a beam from each magnetic pole.

The two close pairs trade gas. Where the winds of E1 and E1b run into each other stands a glowing, churning front,
and X1b pours a stream of gas across to the black hole X1, which winds in round it.

The faces and coronas are worked out pixel by pixel by a shader: granules that boil, filaments on the hot stars, a few
great churning cells on the giants, and rays that stream away. The pack carries one build of it for Windows, one for
macOS and one for Linux, and the game loads the one that matches; where none can run, the same stars are drawn from
simpler shapes. The macOS and Linux builds have not been tried on those systems yet: if a star looks wrong there, set
`starShaders = false` (see below).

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
| PXA-A1, F1, F2 | white and yellow-white stars | the outer cluster, nearly circular |
| PXA-Y1, Y2 | yellow stars like the Sun | the outer cluster |
| PXA-K1, K2, K3 | two orange dwarfs and an orange subgiant | the outer cluster |
| PXA-M2, M3, M4 | flaring red dwarfs | the outer cluster |
| PXA-C1 | a carbon star, deep red | the outer cluster |

## Worlds of the stars
Eighteen stars have worlds: 58 planets and moons, one of them a comet. Each star lights its own.

Every one has its own map. Rocky worlds carry two landmarks in a mix no other has (great rifts, ringed impact basins,
ray craters, lone volcanoes, ice spirals, canyon mazes and more), each living world has its own layout of land and sea,
and every giant shows something the others lack, from a hexagon at one pole to a single storm wider than a planet.

### The outer systems (reached by the Azure, Gold, Amber and Crimson roads)
| Star | Worlds (moons after their planet) |
|---|---|
| PXA-A1 | Haskel, a glazed black rock; Pellorin, a dark wine-red giant, with Ysmere |
| PXA-F1 | Corvenne, red mesas; **Maubrel**, blue seas and teal forests; Ostrey, a ringed golden giant, with Quenby |
| PXA-F2 | Delvaro, straw dunes; Sivrane, a steel-blue giant, with Hollin |
| PXA-Y1 | Kethra, a baked rock; **Brisael**, the most home-like; Vandrel, a ringed rose giant, with Oriq and **Lumeth** |
| PXA-Y2 | Gresk, dark canyons; **Faruna**, olive coasts; Nimbari, white ice split by one vast chasm |
| PXA-K1 | Solvash, dunes under orange haze; **Irrel**, permanent autumn; Morvath, an olive giant, with Caddoc |
| PXA-K2 | Arvund, slate craters; **Zephrine**, almost all ocean; Duskel, rose-stained ice |
| PXA-K3 | Hethrin, lava under sulphur skies; Olvarre, an ember-red giant, with Skerrow |
| PXA-M2 | Rukmar, blood-red lava; **Yselde**, crimson forests; Torvik, grey-green ice; Embrel, a red cinder |
| PXA-M3 | Azrik, glowing from the tides; Belune, mauve dunes; **Corrim**, black vegetation; Dathe and Enniv, ice |
| PXA-M4 | Voshti, tar pools; Wenlo, sea-green ice |
| PXA-C1 | Ghorran, falling soot; Maelith, a ringed violet giant, with Nokta |

**Bold** worlds have breathable air and seas.

### The first six stars (reached by the Jade and Violet roads)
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
StellarEffects' shaders are built for Windows only. On macOS and Linux none of its effects appear, so the pack draws
without it there: Singularity's disk for Phoenix A, and its own coronas, winds and magnetar. Neither system has been
tested by the author yet; reports are welcome on GitHub.

`Configs/StellarEffects.cfg` loads only if that mod is present. On Windows it adds:
- a raymarched disk for Phoenix A, with the far side of the disk bent over and under the hole (background stars are
  not bent). The plugin's stand-in disk and dust sparks switch off. Its jets stay, and replace Stellar Effects' own.
  PXA-X1 gets a small black hole, with short jets drawn by the plugin;
- spinning beams and a magnetic field for the magnetar PXA-P1 (one turn in 3.76 s);
- nebulae round PXA-V1 (two lobes), PXA-W1 (a ring holding its worlds) and PXA-G1 (a dust cocoon);
- boiling-off tails on Ixmeru, Thessryn and the comet Skeldrin, and aurorae on Quillara and Aldwen
  (left to Realistic Volumetric Aurorae where that is installed too, so that no world has two).

The plugin also draws the magnetar's beams and glare smaller as you come close, so that its sky stays dark, and turns
those three tails to point away from their stars (versions 1.3 to 1.5 of Stellar Effects).

## With the visual mods installed
Each of these loads only if its mod is there.
- **Scatterer** (Configs/Scatterer*.cfg): a sky and glowing limb for every world with air (31 of them), each lit by
  its own star, seas on the living worlds and Nidelle, and eclipses from moons. It needs a Scatterer config pack, such
  as StockScattererConfigs. The first load after installing takes longer while Scatterer works out the new skies.
- **blackrack's volumetric clouds, V5** (Configs/Clouds*.cfg): water weather over the living worlds (turning storms
  with their fronts, round storms with clear eyes, fields of small cloud, towering thunderheads and silent lightning
  over most), dust walls and streaks over the cold ones, banded overcast under the thick atmospheres, a deep banded
  deck with drifting storms and lightning on every giant, high wisps over all of them, and eclipse shadows. The free EVE
  draws only the flat layers. The giants' decks show only in flight.
  Under them there is weather (Configs/Weather.cfg): rain below the tall clouds of the living worlds and Nidelle, snow
  towards their poles, dust storms on the cold deserts, falling ash and soot on Hethrin, Rukmar and Ghorran. It is
  silent. To do without it, delete that file.
- **Parallax Continued** (Configs/Parallax.cfg, Scatters.cfg): close-up terrain on all 61 worlds with ground, textured
  by height and slope, coloured by each world's own map, and each with a mix of ground no other world has. On it stand
  that world's own structures: basalt columns, chimneys, arches, crystal clusters, ice blades, rock spires and more,
  with its own small stones underfoot, and trees, mushrooms and stranger plants on the living worlds. They stand in
  groups, with open ground between. Kilometres apart, and shaped differently on every world, stand far larger ones, 40
  to 120 m tall: clusters of glassy crystal, geodes, arches, waves of stone, cubes of metal, a tree of three storeys.
  The large ones are solid, and where such a top is flat enough you can land on it. If the frame rate drops, lower the
  scatter density in Parallax Continued's settings.
- **Firefly** (Configs/Firefly.cfg): orange-violet reentry in breathable air, rose in thin carbon dioxide, yellow in
  thick air, pink-violet on the giants.
- **Realistic Volumetric Aurorae** (Configs/Aurora.cfg): auroras on the giants and the living worlds, brightest
  under the red dwarfs. They drift and fold while you watch, and every three quarters of an hour or so a storm
  brightens them and brings more ribbons.

## The jets
Beyond the hole the jets flare out and then narrow to a cone, pinching and swelling as they go. The one coming
towards you is brighter than the one going away. Their walls shine more than their middle and are full of twisting
wisps; a spine of bright beads winds unevenly down the middle, patchy magnetic threads wind round them, and blobs fly
outwards past fixed shock spots. At its end each jet piles up into a lobe, a lumpy cloud thrown back towards the hole:
white at its head, pink in the middle, dull red behind. Looking straight down a jet it becomes a soft glow running out
to its lobe.

With Stellar Effects, leave "jets" off for Phoenix A and PXA-X1 in its window: switched on, it draws a second jet over
these. Its disk is painted late, so the plugin draws the jet on your side of the disk after it, and the other before.

## Coronas and lens flares
Every star in the nucleus has an animated corona of its own, by its kind and its name: long fine streamers on the
hot stars, a spiral wind on the Wolf-Rayets, shells thrown off by the luminous blue variable, loops and slow plumes
on the red giants, rings with each flash of the magnetar, a tight crown on the white dwarf. Curtains of light
stand among the rays, folded like an aurora's, and shade into another colour with height: violet over the blue stars, rose
over the yellow ones, crimson over the red. Now and then a star erupts, in one of eight ways: a great rope of twisted gas
rises with both feet still on the star and a bright front ahead of it, a loop lifts off and tears one leg free, a jet
twists out near a pole, a bubble swells away round a dark hollow, blobs leave one after another, a spray or a column of
gas falls back, or the whole thing stalls and rains down again. Each kind of star leans to its own. The two black holes
carry a flickering knot of hot gas over and under their disks. Come close to a bright one and it flares in the
lens (starburst, streak, ghost images, a faint rainbow ring). As you draw nearer, the rays and the ring fade and its face
comes out of the glare little by little: white-hot at first, then in its own colours. Planets and moons in the way hide
it. Kerbol is untouched.
`coronaBrightness` and `flareBrightness` in `Configs/Sky.cfg` set their strength; 0 turns either off.
`coronaBrightness` also sets the glow at a star's edge, its fringe, arches and flares, the magnetar's field and the gas
between the close pairs.

Not every star is a ball. The young blue ones turn so fast that they bulge at the waist, and three of them have thrown off
a ring of glowing red gas. The close pair PXA-E1 and E1b pull each other egg-shaped, and the star that feeds PXA-X1 is drawn
out to a tip, where its gas stream leaves it.

## Lava that glows by night
On eight molten worlds (Veshtal, Haskel, Azrik, Ixmeru, Hethrin, Rukmar, Calivarn and Vardusk) the lava lights the night
side, dull red to orange, from far off and down to the ground, where it shines through the cracks underfoot.
`Configs/Glow.cfg` sets how bright, world by world; 0 turns it off.

## Solar wind
Every star blows a wind of its own: streaks of gas leaving it in all directions, gathered into spiral streams by the
star's turning, and now and then a cloud thrown off behind a bright front. Wolf-Rayets and hot stars blow hard and
fast, red giants slowly and thickly, red dwarfs erupt often. It shows once you are near enough for it to spread
across a degree or so. It is a picture only: it does not push or heat a ship.

## The wider sky, and the giants
Inside the nucleus the sky is crowded with stars, thickening towards the black hole (they are too many to be
bodies: points you cannot fly to). From Kerbin the host galaxy shows its star clouds, dust lanes, globular clusters
and neighbouring galaxies. The twelve gas giants have curling bands, eddies and polar storms; five of them have
rings (looks only: you can fly through them). Polar ice on the rocky worlds has torn edges.
`fieldBrightness` and `galaxyBrightness` in `Configs/Sky.cfg` set the strength of the two skies.

## Kerbol from far away
Some sun flare packs keep Kerbol's flare at the same strength at any distance. The plugin fades it between 2e12 and
5e13 m from Kerbol, well beyond the outermost stock planet, and leaves a faint star. Turn this off with
`dimDistantKerbol = false` in `Configs/Sky.cfg`.

## Starting out there (the home switch)
A new game can begin with the Space Center on one of nine worlds of the pack instead of Kerbin. Write the world's name
in place of `False` in `GameData/PhoenixA/HomeSwitch.cfg` (the file lists them, with what each is like), then start a
NEW game. Kerbin becomes a far-off world worth exploring: it has no launch sites then, and its science is worth more.
Every star keeps the strength it was made with.
- Keep each save with the setting it was begun with. An update of the pack puts the file back to `False`; the file says
  how to keep your choice in a file of your own.
- If the name is none of the nine (`False` or `Kerbin` keep the Space Center on Kerbin), or another mod's home switch is
  on as well, a message at the Space Center says so.
- With another pack's home switch on instead (Cosmic Serenity's or Kcalbeloh's), this pack's stars still keep their
  strength. Kcalbeloh's gives the name Kerbin to its own world and keeps the old Kerbin as Nibrek: the gate to Phoenix A
  stays with it, beyond Minmus as always. With Kcalbeloh's `RemoveKerbolWhenHomeSwitch` on, or its `Wormholes` off,
  Nibrek is gone or out of reach, and the gate hangs close over the new home instead.
- Use one home switch at a time.

## Settings
`Configs/Sky.cfg`: brightness of jets, lobes, galaxy, core, stars, solar wind and gates (`windBrightness`,
`gateBrightness`), `starSurfaces = true|false` (the stars' own faces), `starShaders = true|false` (the per-pixel
faces and coronas; set it to false if a star looks wrong or the frame rate drops near one), and `standIn = auto|always|never`
(the simpler black hole drawn when the real one is too far away for the game's camera). `auto` leaves Phoenix A
to Stellar Effects when that is installed; if you switch off or remove Phoenix A's black hole in Stellar Effects' window, use `always`.

### Lower-end computers
Singularity draws every wormhole and black hole through a 2048 pixel map, over 100 MB of video memory each, and this
pack has 37. `saveLensMemory = true` lets go of the maps of gates too far off to see. `lensQuality = auto` also has
Singularity draw smaller maps on a smaller computer: 1024 pixels with less than 11 GB of graphics memory, 512 with less
than about 5 GB or with under 11 GB of system memory. `high`, `medium` and `low` choose full size, 1024 and 512
yourself. Singularity has one size for all mods, so other lenses get it too; restart the game after changing it.
`starShaders = false` helps if the frame rate drops near a star on integrated graphics.

## If something odd shows up near the black hole
Press Ctrl+Shift+F10 (map view, tracking station, flight or space centre). Each press steps through:
everything, nothing, no stand-in black hole, no jets, no filaments, no stars, no Unity prefabs, no coronas or lens flares, no solar wind or wormhole effects; a message names the
step and KSP.log gets a `[PhoenixSky]` line. If the odd shape is still there with "nothing", it is
drawn by the game or another mod, not this one.

## Removing it
Bring your craft home first, then delete `GameData/PhoenixA`. A game begun with the home switch on cannot be played
without the pack.

## About
All textures, configs, names and code here are original; the textures are generated from noise.
Figures: black hole mass about 100 billion Suns (a model estimate), jet lobes 13 and 20 kpc,
central galaxy about 110 kpc across. Sources: https://en.wikipedia.org/wiki/Phoenix_Cluster and
https://arxiv.org/abs/2004.05724 . The planets are invented.
