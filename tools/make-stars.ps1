# Writes Configs\Stars.cfg from the table below, so the whole nucleus is defined in one place.
#   .\build.ps1 stars
$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture
$out = Join-Path (Split-Path $PSScriptRoot -Parent) 'GameData\PhoenixA\Configs\Stars.cfg'

$Rs = 2.954e13          # Phoenix A horizon radius, game scale
$SunMu = 1.32746e18     # GM of one Sun at the pack's 1:100 mass scale

# colour sets: surface glow, hot spots, rim / glint colour / orbit line
$looks = @{
    O   = @('0.52,0.66,1.00', '0.86,0.92,1.00', '0.42,0.52,0.95', '0.62,0.74,1.00')
    B   = @('0.66,0.78,1.00', '0.92,0.96,1.00', '0.55,0.66,0.98', '0.74,0.84,1.00')
    WR  = @('0.50,0.58,1.00', '0.82,0.72,1.00', '0.55,0.40,0.95', '0.72,0.64,1.00')
    LBV = @('0.74,0.83,1.00', '1.00,0.95,0.90', '0.66,0.70,0.95', '0.86,0.90,1.00')
    K   = @('1.00,0.64,0.28', '1.00,0.78,0.46', '0.72,0.36,0.12', '1.00,0.72,0.40')
    M   = @('1.00,0.44,0.18', '0.90,0.28,0.10', '0.50,0.12,0.05', '1.00,0.50,0.24')
    DST = @('0.80,0.30,0.18', '0.95,0.46,0.24', '0.35,0.10,0.07', '1.00,0.42,0.26')
    NS  = @('0.84,0.88,1.00', '1.00,1.00,1.00', '0.60,0.66,1.00', '0.80,0.84,1.00')
    WD  = @('0.90,0.94,1.00', '1.00,1.00,1.00', '0.70,0.76,0.95', '0.92,0.95,1.00')
    A   = @('0.86,0.90,1.00', '0.96,0.97,1.00', '0.72,0.76,0.95', '0.87,0.91,1.00')
    F   = @('1.00,0.95,0.86', '1.00,0.98,0.94', '0.88,0.80,0.64', '1.00,0.95,0.86')
    G   = @('1.00,0.88,0.64', '1.00,0.95,0.82', '0.84,0.58,0.28', '1.00,0.90,0.70')
    KD  = @('1.00,0.74,0.44', '1.00,0.85,0.60', '0.76,0.42,0.17', '1.00,0.77,0.50')
    MD  = @('1.00,0.55,0.28', '1.00,0.68,0.40', '0.60,0.22,0.09', '1.00,0.60,0.34')
    C   = @('1.00,0.34,0.13', '1.00,0.50,0.21', '0.43,0.09,0.04', '1.00,0.38,0.17')
    BH  = @('0,0,0', '0,0,0', '0,0,0', '0.70,0.45,1.00')
}

# name, parent, sma (horizon radii around PhoenixA, metres otherwise), e, inc, LAN, argPe, M0,
# mass (Suns), radius (m), luminosity (Suns), SOI (m), colours, glint look, gives light, description
$stars = @(
    # --- inner "S" stars: young blue stars on very stretched orbits at every angle
    @('S1','PhoenixA', 300,0.88, 128,212, 74,0.3, 12,3.48e8,5000,5e10,'B','star',$true, 'An S-star: a young blue star on a stretched orbit that carries it from the edge of the accretion disk far out and back. Stars like it are tracked around the black hole at the centre of our own galaxy.'),
    @('S2','PhoenixA', 800,0.97,  48, 15,190,4.7, 14,4.17e8,10000,5e10,'B','star',$true, 'A hot S-star on a long thin ellipse, tilted at its own angle like each of its neighbours.'),
    @('S3','PhoenixA',1500,0.985,100,301,337,1.9,  8,2.78e8,2000,5e10,'B','star',$true, 'The most extreme plunger of the S-stars. At closest approach it whips past the black hole at about twenty thousand kilometres a second.'),
    @('S4','PhoenixA', 550,0.76,  22,140,255,3.2, 17,4.87e8,40000,5e10,'B','star',$true, 'A bright early B star, one of the rounder orbits among the S-stars.'),
    @('S5','PhoenixA',2200,0.92, 164, 77,121,5.6,3.5,2.09e8,200,6e11,'B','star',$true, 'A smaller and cooler S-star, circling backwards compared with the planets. Worlds circle it.'),
    # --- young massive stars sharing one tilted disk
    @('D1','PhoenixA',2100,0.30, 105, 40, 10,0.8, 40,8.35e8,500000,5e10,'O','star',$true, 'A blazing O-type star, one of a ring of young giants that formed together and still circle in one tilted plane.'),
    @('D2','PhoenixA',2600,0.22, 108, 43,130,2.4, 25,1.39e9,200000,5e10,'O','star',$true, 'An O-type supergiant of the young disk.'),
    @('D3','PhoenixA',3000,0.35, 103, 38,250,4.0, 20,3.48e8,300000,5e10,'WR','wind',$true, 'A Wolf-Rayet star, shedding its outer layers in a fierce wind rich in nitrogen.'),
    @('D4','PhoenixA',3600,0.40, 106, 41,305,5.3, 15,2.09e8,200000,5e10,'WR','wind',$true, 'A Wolf-Rayet star blowing off carbon-rich gas that condenses into dust.'),
    @('E1','PhoenixA',3300,0.28, 104, 39, 75,1.5, 50,1.39e9,400000,5e10,'O','star',$true, 'The larger half of a tight pair of massive stars that circle each other every few days while they orbit the black hole.'),
    @('E1b','PHA_E1',4.5e9,0.0,    0,  0,  0,0.0, 45,1.25e9,300000,2e9,'O','star',$true, 'Companion of PXA-E1. Seen edge-on, each star eclipses the other.'),
    @('V1','PhoenixA',4200,0.45,  61,266, 15,2.2, 60,6.26e9,1000000,5e10,'LBV','wind',$true, 'A luminous blue variable: enormous, unstable and prone to violent outbursts.'),
    # --- old stars: most of any galaxy's central cluster, on orbits with no common plane
    @('R1','PhoenixA',4500,0.60,  77,170, 40,1.1,1.5,1.74e9,300,3e12,'K','star',$true, 'An old orange giant, typical of the ancient stars that make up most of a central star cluster. Worlds circle it.'),
    @('R2','PhoenixA',5200,0.30,  14,330,200,3.7,1.2,6.96e9,2000,5e12,'M','star',$true, 'A red giant of the old population. Worlds circle it.'),
    @('R3','PhoenixA',6000,0.55, 143,115,290,0.2,1.5,2.09e10,8000,7e12,'M','star',$true, 'A swollen, ageing red star near the end of its life. Worlds circle it.'),
    @('M1','PhoenixA',5600,0.35,  96,200,150,4.5, 18,5.57e10,100000,5e11,'M','star',$true, 'A red supergiant. Put it where Kerbol is and its surface would lie four times farther out than the orbit of Kerbin.'),
    # --- the oddities
    @('G1','PhoenixA', 900,0.96,  58, 64, 98,6.0,  2,4.17e8,30,5e10,'DST','cloud',$true, 'A dusty object that looks like a gas cloud but moves like a star, probably a star wrapped in dust. It is drawn out as it dives toward the black hole.'),
    @('P1','PhoenixA',1200,0.70, 119,345,312,2.9,1.4,1500,0.4,5e10,'NS','pulsar',$true, 'A magnetar: a neutron star only a few kilometres across with a colossal magnetic field. It flashes every 3.76 seconds, like the one found near the centre of our galaxy. Worlds circle it.'),
    @('W1','PhoenixA',4000,0.50,  33,255,170,5.0,0.6,9e5,0.01,1e11,'WD','compact',$true, 'A white dwarf: the dense leftover core of a dead star. Worlds circle it.'),
    @('X1','PhoenixA',1800,0.65, 156,182, 28,3.4, 20,5900,0,5e10,'BH','hole',$false, 'A small black hole, the remains of a giant star, drawing gas from its companion into a hot disk.'),
    @('X1b','PHA_X1',2e9,0.0,     20, 60,  0,1.0,  8,2.78e8,3000,8e8,'B','star',$true, 'The star feeding PXA-X1.'),
    # --- the outer cluster: calm, long-lived stars far out, each with worlds (src\texgen\Outer.cs)
    @('A1','PhoenixA',6400,0.05,  41, 20, 10,0.5,2.1,1.25e8,22,6e11,'A','star',$true, 'A white star of the outer cluster, hotter and brighter than a kerbal sun. Worlds circle it.'),
    @('F1','PhoenixA',6700,0.08, 118, 95, 60,2.1,1.4,1.0e8,3.2,2.2e11,'F','star',$true, 'A yellow-white star with a living world. Worlds circle it.'),
    @('F2','PhoenixA',7000,0.03,  72,250,130,4.4,1.25,9.0e7,2.1,1.8e11,'F','star',$true, 'A pale yellow star in the outer cluster. Worlds circle it.'),
    @('Y1','PhoenixA',6550,0.06, 160,185,200,1.2,1.0,6.96e7,1.0,1.3e11,'G','star',$true, 'A quiet yellow star, the closest thing in the nucleus to home. Worlds circle it.'),
    @('Y2','PhoenixA',7250,0.04,  25,300,280,3.6,0.92,6.2e7,0.75,1.1e11,'G','star',$true, 'A yellow star a little smaller than its neighbour. Worlds circle it.'),
    @('K1','PhoenixA',7500,0.07,  99, 60,340,5.4,0.78,5.2e7,0.36,8e10,'KD','star',$true, 'An orange dwarf that will burn for many times the age of the galaxy. Worlds circle it.'),
    @('K2','PhoenixA',7800,0.05, 135,150, 80,0.9,0.68,4.7e7,0.2,6e10,'KD','star',$true, 'A small orange star. Worlds circle it.'),
    @('K3','PhoenixA',8050,0.09,  55,330,170,2.7,1.6,3.6e8,14,5e11,'K','star',$true, 'An orange subgiant that has used up its core and begun to swell. Worlds circle it.'),
    @('M2','PhoenixA',6900,0.02,  12,210,240,5.9,0.4,2.8e7,0.025,5e10,'MD','star',$true, 'A restless red dwarf, spotted and forever flaring. Worlds huddle close round it.'),
    @('M3','PhoenixA',7600,0.04, 150, 35,310,1.7,0.12,9.5e6,0.004,5e10,'MD','star',$true, 'A tiny red dwarf, barely larger than a giant planet, with five worlds packed around it.'),
    @('M4','PhoenixA',8300,0.06,  88,130, 20,4.9,0.25,1.9e7,0.011,5e10,'MD','star',$true, 'A dim red dwarf at the edge of the cluster. Worlds circle it.'),
    @('C1','PhoenixA',8700,0.02,  33,275,100,3.1,2.0,1.5e10,5000,9e12,'C','star',$true, 'A carbon star: an old giant so thick with soot that its light comes out deep red. Worlds circle it.')
)
# the sky glint of the objects that give no light of their own (X-ray brightness stand-in)
$glintOnly = @{ P1 = 200; X1 = 20 }
# At their true strength the giants would burn anything that came near. A star with worlds keeps it all (they need the
# light); one without gives at most this many Suns' worth of heat, so it can be flown up to. X1b is held to one: it sits
# right beside the small black hole, which could not be visited otherwise. They all still look as bright as before.
$heatCap = @{ S1 = 10; S2 = 10; S3 = 10; S4 = 10; D1 = 10; D2 = 10; D3 = 10; D4 = 10; E1 = 10; E1b = 10; V1 = 10; M1 = 10; G1 = 10; X1b = 1 }
# close pairs, set on the smaller star: whose wind its own runs into, or whom its gas pours onto
$pairs = @{ E1b = "`tshockWith = PHA_E1`n"; X1b = "`tfeeds = PHA_X1`n" }

function N($v) { [string]::Format($inv, '{0:G7}', [double]$v) }
function Curve($au, $top) {
    $keys = @(@(0, $top), @($au, (0.9 * $top)), @((3 * $au), (0.35 * $top)), @((8 * $au), 0))
    $world = ($keys | ForEach-Object { "`t`t`t`t`tkey = $(N $_[0]) $(N $_[1]) 0 0" }) -join "`n"
    $scaled = ($keys | ForEach-Object { "`t`t`t`t`tkey = $(N ($_[0] / 6000)) $(N $_[1]) 0 0" }) -join "`n"
    return @($world, $scaled)
}

$bodies = New-Object System.Text.StringBuilder
$sky = New-Object System.Text.StringBuilder
$index = 7314
foreach ($s in $stars) {
    $name, $parent, $sma, $e, $inc, $lan, $argpe, $m0, $mass, $radius, $lum, $soi, $col, $look, $gives, $text = $s
    if ($name -eq 'A1') { $index = 7351 }          # 7335-7350 belong to the first worlds
    $c = $looks[$col]
    if ($parent -eq 'PhoenixA') { $sma = $sma * $Rs }
    $au = 1.36e10 * [Math]::Sqrt([Math]::Max([double]$lum, 0.01))
    # Kopernicus reads "luminosity" as the light the star gives at Kerbin's distance from Kerbol (13599840256 m),
    # whatever sunAU says. So this number carries the star's brightness: 1360 there means 1360 at $au, unless capped.
    $heat = if ($heatCap.ContainsKey($name)) { [Math]::Min([double]$lum, [double]$heatCap[$name]) } else { [double]$lum }
    $flux = if ($lum -gt 0) { 1360 * [Math]::Pow(1.36e10 * [Math]::Sqrt([Math]::Max($heat, 0.01)) / 13599840256.0, 2) } else { 0 }
    $curves = Curve $au 1.0
    $iva = Curve $au 0.9
    $light = $c[3]
    $alt = [Math]::Max([double]$radius, 20000)
    # 25 hours a turn, unless that would fling the star apart: a giant takes long enough that its equator moves at no
    # more than 0.3 of the speed that would tear it off
    $breakUp = [Math]::Sqrt($mass * $SunMu / [double]$radius)
    $spin = [Math]::Max(90000, [Math]::Ceiling(2 * [Math]::PI * [double]$radius / (0.3 * $breakUp)))
    # the kind of animated corona and lens flare the plugin gives it (src\plugin\SkyCorona.cs, GlowStyles)
    $corona = @{ O = 'hot'; B = 'blue'; WR = 'wolf'; LBV = 'variable'; K = 'orange'; M = 'red'; DST = 'dust'; NS = 'magnetar'; WD = 'dwarf'; BH = 'hole'
                 A = 'white'; F = 'white'; G = 'yellow'; KD = 'orange'; MD = 'ember'; C = 'carbon' }[$col]
    if ($name -eq 'M1') { $corona = 'supergiant' }
    $warp = (@(0, 0.02, 0.05, 0.1, 0.25, 0.5, 1, 2) | ForEach-Object { N ($_ * $alt) }) -join ' '
    [void]$bodies.Append(@"
	Body
	{
		name = PHA_$name
		identifier = PhoenixA/PHA_$name
		cacheFile = PhoenixA/Cache/PHA_$name.bin
		requestedFlightGlobalsIndex = $index
		Template
		{
			name = Sun
			removeCoronas = true
		}
		Properties
		{
			displayName = PXA-$name^N
			description = $text
			radius = $(N $radius)
			gravParameter = $(N ($mass * $SunMu))
			sphereOfInfluence = $(N $soi)
			rotationPeriod = $(N $spin)
			maxZoom = $(N ([Math]::Max(3 * [double]$radius, 20000)))
			timewarpAltitudeLimits = $warp
			ScienceValues
			{
				flyingLowDataValue = 20
				flyingHighDataValue = 16
				inSpaceLowDataValue = 14
				inSpaceHighDataValue = 10
				recoveryValue = 18
				spaceAltitudeThreshold = $(N (2 * $alt))
			}
		}
		Orbit
		{
			referenceBody = $parent
			semiMajorAxis = $(N $sma)
			eccentricity = $(N $e)
			inclination = $(N $inc)
			longitudeOfAscendingNode = $(N $lan)
			argumentOfPeriapsis = $(N $argpe)
			meanAnomalyAtEpoch = $(N $m0)
			epoch = 0
			color = $light,1
		}
		ScaledVersion
		{
			type = Star
			fadeStart = 0
			fadeEnd = 0
			Light
			{
				sunlightColor = $light,1
				scaledSunlightColor = $light,1
				IVASunColor = $light,1
				ambientLightColor = 0.03,0.03,0.035,1
				sunLensFlareColor = 0,0,0,1
				givesOffLight = $(if ($gives) { 'true' } else { 'false' })
				sunAU = $(N $au)
				luminosity = $(N $flux)
				insolation = 0.15
				sunlightShadowStrength = 0.9
				IntensityCurve
				{
$($curves[0])
				}
				ScaledIntensityCurve
				{
$($curves[1])
				}
				IVAIntensityCurve
				{
$($iva[0])
				}
				brightnessCurve
				{
					key = 0 0
					key = 1 0
				}
			}
			Material
			{
				emitColor0 = $($c[0]),1
				emitColor1 = $($c[1]),1
				sunspotColor = $($c[2]),1
				rimColor = $($c[0]),1
				rimPower = 0.8
				rimBlend = 0.4
			}
		}
	}

"@)
    $glint = if ($glintOnly.ContainsKey($name)) { $glintOnly[$name] } else { $lum }
    [void]$sky.Append("PHOENIX_STAR`n{`n`tbody = PHA_$name`n`tcolour = $light`n`tluminosity = $(N $glint)`n`tlook = $look`n`tcorona = $corona`n$($pairs[$name])}`n")
    $index++
}

$header = @"
// Generated by tools\make-stars.ps1 - edit the table there, not this file.
// Stars of the nucleus, after what is seen around real supermassive black holes:
//   S1-S5  young blue "S-stars" on very stretched orbits at all angles
//   D1-D4, E1/E1b  young massive stars (O, Wolf-Rayet, an eclipsing pair) in one tilted disk
//   V1 luminous blue variable    R1-R3 old giants    M1 red supergiant
//   G1 dust-wrapped object    P1 magnetar    W1 white dwarf    X1/X1b black hole feeding on a star
//   A1, F1-F2, Y1-Y2, K1-K3, M2-M4, C1: the outer cluster, each with its own worlds
"@
$tail = @"
// The small black hole bends light too.
Singularity:NEEDS[Singularity,KopernicusExpansion]
{
	Singularity_object
	{
		name = PHA_X1
		gravity = 0.26
		hideCelestialBody = True
		useAccretionDisk = True
		useRadialTextureMapping = True
		accretionDiskNormal = 0.3,0.9,0.2
		accretionDiskInnerRadius = 17700
		accretionDiskOuterRadius = 400000
		accretionDiskRotationSpeed = -6
		accretionDiskTexturePath = PhoenixA/Textures/PluginData/AccretionDisk.png
		scaleEnclosingMesh = 1.2
	}
}

// How the PhoenixSky plugin draws each star from far away.
"@
$text = "$header`n@Kopernicus:FOR[PhoenixA]:NEEDS[Singularity,KopernicusExpansion]`n{`n$($bodies.ToString().TrimEnd())`n}`n`n$tail`n$($sky.ToString())"
[IO.File]::WriteAllText($out, ($text -replace "`r`n", "`n"), (New-Object Text.UTF8Encoding($false)))
"wrote $($stars.Count) stars to $out"
