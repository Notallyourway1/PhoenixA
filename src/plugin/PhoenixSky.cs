using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

namespace PhoenixSky
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class PhoenixSkyLoader : MonoBehaviour
    {
        void Start()
        {
            GameObject go = new GameObject("PhoenixSky");
            DontDestroyOnLoad(go);
            go.AddComponent<SkyRenderer>();
        }
    }

    internal class SkySettings
    {
        public string Body = "PhoenixA", StandIn = "auto", LensQuality = "auto";
        public double HorizonRadius, VirtualDistance, NorthJet, SouthJet, GalaxyRadius, FilamentLength;
        public double Opening, Wobble;
        public string Decorator = "auto";
        public float JetLight = 1f, LobeLight = 1f, GalaxyLight = 1f, CoreLight = 1f, StarLight = 1f;
        public float CoronaLight = 1f, FlareLight = 1f, FieldLight = 1f, WindLight = 1f, GateLight = 1f, MeteorLight = 1f;

        public bool DimKerbol = true, Surfaces = true, StarShaders = true, SaveLensMemory = true;
        public double KerbolFadeStart, KerbolFadeEnd;
        public readonly List<SmallJet> SmallJets = new List<SmallJet>();
        public readonly List<StarLook> Stars = new List<StarLook>();
        public readonly List<GateLook> Gates = new List<GateLook>();

        public SkyLook Look()
        {
            return new SkyLook
            {
                HorizonRadius = HorizonRadius, NorthJet = NorthJet, SouthJet = SouthJet, GalaxyRadius = GalaxyRadius,
                FilamentLength = FilamentLength, Opening = Opening, Wobble = Wobble,
                JetLight = JetLight, LobeLight = LobeLight, GalaxyLight = GalaxyLight, CoreLight = CoreLight
            };
        }

        static void LoadStars(SkySettings s)
        {
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHOENIX_STAR"))
            {
                if (!n.HasValue("body") || !n.HasValue("colour")) continue;
                StarLook star = new StarLook();
                star.Body = n.GetValue("body").Trim();
                if (n.HasValue("look")) star.Look = n.GetValue("look").Trim().ToLowerInvariant();
                if (n.HasValue("corona")) star.Kind = n.GetValue("corona").Trim().ToLowerInvariant();
                star.Luminosity = Number(n, "luminosity", 1);
                star.Colour = ReadColour(n);
                star.Glow = GlowStyles.For(star.Kind, star.Body);
                // how often a real star of its kind throws something off, and how long that takes to be gone, in days
                if (n.HasValue("eruptsEvery") && n.HasValue("eruptionLasts"))
                    star.Glow.Eruptions = SkyEruptions.AtOnce(Number(n, "eruptsEvery", 0), Number(n, "eruptionLasts", 0));
                if (n.HasValue("shockWith")) star.ShockWith = n.GetValue("shockWith").Trim();
                if (n.HasValue("feeds")) star.Feeds = n.GetValue("feeds").Trim();
                s.Stars.Add(star);
            }
        }

        // The wormholes to dress: each PHOENIX_GATE node, with the size of its window from its Singularity entry.
        static void LoadGates(SkySettings s)
        {
            Dictionary<string, ConfigNode> lenses = new Dictionary<string, ConfigNode>();
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("Singularity"))
                foreach (ConfigNode o in n.GetNodes("Singularity_object"))
                    if (o.HasValue("name")) lenses[o.GetValue("name").Trim()] = o;
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHOENIX_GATE"))
            {
                if (!n.HasValue("body")) continue;
                GateLook gate = new GateLook { Body = n.GetValue("body").Trim() };
                ConfigNode lens;
                if (!lenses.TryGetValue(gate.Body, out lens)) continue;
                double gravity = Number(lens, "gravity", 0.5);
                gate.Throat = SkyGate.Throat(gravity);
                gate.Lens = SkyGate.Lens(gravity, Number(lens, "scaleEnclosingMesh", 0.3));
                gate.Colour = ReadColour(n);
                gate.Seed = GlowStyles.SeedOf(gate.Body);
                s.Gates.Add(gate);
            }
        }

        static Color ReadColour(ConfigNode n)
        {
            // the array form on purpose: a newer .NET has Split(char), which KSP 1.12.5 does not, and a plain
            // Split(',') built there binds to it
            string[] c = n.HasValue("colour") ? n.GetValue("colour").Split(new[] { ',' }) : new string[0];
            float r = 1f, g = 1f, b = 1f;
            if (c.Length >= 3)
            {
                float.TryParse(c[0], NumberStyles.Float, CultureInfo.InvariantCulture, out r);
                float.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out g);
                float.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out b);
            }
            return new Color(r, g, b);
        }

        public static SkySettings Load()
        {
            ConfigNode[] nodes = GameDatabase.Instance.GetConfigNodes("PHOENIX_SKY");
            if (nodes == null || nodes.Length == 0) return null;
            ConfigNode n = nodes[0];
            SkySettings s = new SkySettings();
            if (n.HasValue("body")) s.Body = n.GetValue("body").Trim();
            if (n.HasValue("standIn")) s.StandIn = n.GetValue("standIn").Trim().ToLowerInvariant();
            s.HorizonRadius = Length(n, "horizonRadius", 2.954e13);
            s.VirtualDistance = Length(n, "virtualDistance", 3e20);
            s.NorthJet = Length(n, "northJetLength", 4.011e19);
            s.SouthJet = Length(n, "southJetLength", 6.171e19);
            s.GalaxyRadius = Length(n, "galaxyRadius", 1.697e20);
            s.FilamentLength = Length(n, "filamentLength", 9e19);
            if (n.HasValue("decorator")) s.Decorator = n.GetValue("decorator").Trim().ToLowerInvariant();
            s.Opening = Number(n, "jetOpening", 0.018);
            s.Wobble = Number(n, "jetWobble", 0.035);
            s.JetLight = (float)Number(n, "jetBrightness", 1);
            s.LobeLight = (float)Number(n, "lobeBrightness", 1);
            s.GalaxyLight = (float)Number(n, "galaxyBrightness", 1);
            s.CoreLight = (float)Number(n, "coreBrightness", 1);
            s.StarLight = (float)Number(n, "starBrightness", 1);
            s.CoronaLight = (float)Number(n, "coronaBrightness", 1);
            s.FlareLight = (float)Number(n, "flareBrightness", 1);
            s.FieldLight = (float)Number(n, "fieldBrightness", 1);
            s.WindLight = (float)Number(n, "windBrightness", 1);
            s.GateLight = (float)Number(n, "gateBrightness", 1);
            s.MeteorLight = (float)Number(n, "meteorBrightness", 1);
            if (n.HasValue("dimDistantKerbol")) s.DimKerbol = n.GetValue("dimDistantKerbol").Trim().ToLowerInvariant() != "false";
            if (n.HasValue("starSurfaces")) s.Surfaces = n.GetValue("starSurfaces").Trim().ToLowerInvariant() != "false";
            if (n.HasValue("starShaders")) s.StarShaders = n.GetValue("starShaders").Trim().ToLowerInvariant() != "false";
            if (n.HasValue("saveLensMemory")) s.SaveLensMemory = n.GetValue("saveLensMemory").Trim().ToLowerInvariant() != "false";
            if (n.HasValue("lensQuality")) s.LensQuality = n.GetValue("lensQuality");
            s.KerbolFadeStart = Length(n, "kerbolFadeStart", 2e12);
            s.KerbolFadeEnd = Length(n, "kerbolFadeEnd", 5e13);
            foreach (ConfigNode j in n.GetNodes("SMALL_JET"))
                if (j.HasValue("body")) s.SmallJets.Add(new SmallJet { Body = j.GetValue("body").Trim(), Radii = Length(j, "length", 450) });
            LoadStars(s);
            LoadGates(s);
            return s;
        }

        static double Number(ConfigNode n, string key, double fallback)
        {
            return SkyMath.Setting(n.HasValue(key) ? n.GetValue(key) : null, fallback, false);
        }

        static double Length(ConfigNode n, string key, double fallback)
        {
            return SkyMath.Setting(n.HasValue(key) ? n.GetValue(key) : null, fallback, true);
        }
    }

    // A disk that Singularity has to draw itself, on a computer where StellarEffects cannot.
    internal class DarkDisk
    {
        public string Body;
        public Component Lit;                // the Singularity object it was switched on for: every scene makes a new one
    }

    // the jets of a small black hole: drawn like the big ones, a few thousand kilometres instead of kiloparsecs long
    internal class SmallJet
    {
        public string Body;
        public double Radii;                 // length in the body's radii
        public Vector3d Normal, Across;      // the disk's axis and a direction square to it, before the world's rotation
        public CelestialBody Found;
        public SkyShapes Shapes;
        public float NextSearch;
    }

    internal class GateLook
    {
        public string Body;
        public Color Colour = Color.white;
        public double Throat, Lens;          // metres: the window's radius, and the lens's whole sphere
        public int Seed;
        public CelestialBody Found;
        public float NextSearch;
        public bool Said;
    }

    internal class StarLook
    {
        public string Body, Look = "star", Kind = "blue";
        public string ShockWith, Feeds;       // a close pair: whose wind this one's runs into, or whom its gas pours onto
        public CelestialBody Partner;
        public float NextPartnerSearch;
        public CelestialBody PulledBy;        // who draws it out of round (StarBuild)
        public float NextPullerSearch;
        public GlowStyle Glow;               // its own corona and lens flare
        public bool Said;                    // logged once that its corona is on screen
        public bool Shaded;                  // this frame the star shader has drawn its corona, and its face if that is ours
        public bool Faced;                   // it has drawn its face: that reaches out past the game's ball
        public double Luminosity;
        public Color Colour = Color.white;
        public CelestialBody Found;
        public float NextSearch;
    }

    public class SkyRenderer : MonoBehaviour
    {
        SkySettings settings;
        CelestialBody body;
        SkyLayer halo, filaments, lobes, hotSpots, jetGlow, jetCore, core, diskFar, arc, shadow, ring, diskNear, jetKnots;
        SkyLayer glints, clouds, spikes;
        SkyLayer coronaRays, coronaWisps, coronaLoops;      // loops: soft dots and soft-sided lines: arcs, blazes, prominences
        readonly SkyLayer[] faces = new SkyLayer[SkySurface.Textures.Length];   // one per grain a star's face may wear
        SkyLayer spots, boil, rim;           // spots, the creeping network, and the light and fringe at the edge
        StarShaderPool starShaders;          // draws faces and coronas instead of the above, where it can
        readonly StarUniforms starNumbers = new StarUniforms();
        double proxyRadius;                  // this frame's, for what is not drawn through a SkyLayer
        Vector3 eyeAt;
        int eyeLayer;
        SkyLayer windStreaks, windPuffs;     // the wind and the eruptions: soft dots and soft-sided lines, and ragged clouds
        SkyLayer starGas;                    // fine threads: a magnetar's sheets, a bow shock
        SkyLayer streamDisk, streamStreaks, streamGas;      // what a star loses to the hole it goes round
        SkyLayer bowShell;                   // the thin shells of gas ahead of a fast star and between two stars
        SkyLayer gateLight, gateFlow, gateMotes, gateGlint, gateSpikes;
        GateLayers gateLayers;
        SkyLayer meteors, transitStreaks, transitGlow;
        GateWatch gateWatch = new GateWatch();      // notices a craft going through a wormhole
        float transitAt = -1f;
        Rgba transitColour;
        readonly HashSet<string> drawnByStellarEffects = new HashSet<string>(), coveredByStellarEffects = new HashSet<string>();
        SkyLayer galaxyArt, sparks, fieldLayer;   // the field's mesh is kept from frame to frame
        StarField field;
        Vec3d fieldEye;                            // what the field was last built for
        double fieldRadius;
        float fieldLight;
        SkyLayer nearRing, nearRays, nearWisps, nearGlow;   // a black hole's near-side corona, when its disk is painted late
        FlareLayers flat;                          // lens flares
        GlowStyle holeGlow;
        readonly List<PendingFlare> flares = new List<PendingFlare>();
        readonly List<double> unhidden = new List<double>();
        readonly int[] brightest = new int[MostFlares];
        readonly double[] strengths = new double[MostFlares];
        CelestialBody skyLight;                     // the sun of the air the camera is in, if any
        SkyLayer[] all, inFront;
        SkyLayers front;                     // the jets on the camera's side of a disk that is painted late
        FrontPass frontPass;
        readonly List<SmallJet> smallJets = new List<SmallJet>();
        readonly KerbolDimmer dimmer = new KerbolDimmer();
        LensMemory lensMemory;
        LensSight lensSight;                 // null where there is no Singularity, or another kind
        StellarHole theirHole;               // StellarEffects' own, for the lenses to show
        SkyLayers lensHole;                  // the stand-in one, for what the lenses show from beside and behind the view
        SkyLayer[] lateSky, flareSheets, lensSky, lensOver;      // what the lenses are shown, each in the order it is drawn
        bool forLenses;                      // this is the camera Singularity takes its pictures for
        float kerbolKept = 1f;
        SkyShapes shapes;
        SkyLayers layers;
        readonly DecoratorAnchor decor = new DecoratorAnchor();
        bool ready;
        readonly ErrorStreak errors = new ErrorStreak(30);
        float nextBodySearch, nextStatusCheck;
        double lastStatusAt = double.NegativeInfinity;
        string lastStatusKey = "";
        GameScenes loggedScene = GameScenes.LOADING;

        // Singularity's black hole object, reached by reflection so there is no hard dependency
        Component lens;
        FieldInfo lensMaterial, lensCopyMaterial, lensRenderer;
        bool standingIn, lensHiddenByUs;
        bool otherDrawsHole;              // StellarEffects has its own black hole for our body
        internal static bool DiskPaintedOver { get; private set; }      // the same, for what draws beside this
        readonly List<DarkDisk> disksToRestore = new List<DarkDisk>();   // switched off for StellarEffects, which cannot draw here
        float nextDiskCheck;
        float nextLensSearch;
        int lensSearches;

        void Start()
        {
            try
            {
                settings = SkySettings.Load();
                if (settings == null)
                {
                    Debug.Log("[PhoenixSky] no PHOENIX_SKY config, nothing to draw");
                    return;
                }
                FitLensesToThisComputer();
                ConfigNode theirs = StellarEffectsHole(settings.Body);
                otherDrawsHole = DiskPaintedOver = theirs != null;
                Setup(JetReach(theirs));
                FindSmallJets();
                FindStellarEffectsStars();
                FindDarkDisks();
                if (Patches.Class("Singularity.SingularityObject") != null)
                    Patches.Fit("beside a wormhole the stars, the jets and the black hole go out", delegate { lensSight = new LensSight(coveredByStellarEffects); });
                if (lensSight != null && otherDrawsHole)
                    Patches.Fit("no black hole in what a wormhole's lens shows", delegate { theirHole = new StellarHole(); });
                if (otherDrawsHole)
                    Debug.Log("[PhoenixSky] StellarEffects draws " + settings.Body + ": stand-in black hole off (standIn = always to keep it)");
                ready = true;
                Camera.onPreCull += BeforeCamera;
            }
            catch (Exception e)
            {
                Debug.LogError("[PhoenixSky] setup failed: " + e);
            }
        }

        // checked by assembly, so no hard dependency
        static bool StellarEffectsInstalled()
        {
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                if (a.name == "StellarEffects") return true;
            return false;
        }

        // StellarEffects ships its shaders built for Windows only. On macOS and Linux nothing of its appears, so
        // nothing is left to it there.
        static bool StellarEffectsCanDraw()
        {
            bool windows = Application.platform == RuntimePlatform.WindowsPlayer;
            foreach (Shader s in Resources.FindObjectsOfTypeAll<Shader>())
                if (s != null && s.name == "Hidden/StellarEffects/BlackHole") return SkyMath.OthersCanDraw(true, s.isSupported, windows);
            return SkyMath.OthersCanDraw(false, false, windows);
        }

        // its black hole entry for this body, if it is there to draw it
        static ConfigNode StellarEffectsHole(string bodyName)
        {
            if (!StellarEffectsInstalled() || !StellarEffectsCanDraw()) return null;
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("STELLAREFFECTS_BLACKHOLE"))
                if (n.HasValue("body") && n.GetValue("body").Trim() == bodyName) return n;
            return null;
        }

        // the stars StellarEffects draws a ball of its own for: no face of ours goes over those
        void FindStellarEffectsStars()
        {
            if (!StellarEffectsInstalled() || !StellarEffectsCanDraw()) return;
            foreach (string kind in new[] { "STELLAREFFECTS_NEUTRONSTAR", "STELLAREFFECTS_BLACKHOLE" })
                foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes(kind))
                    if (n.HasValue("body"))
                    {
                        drawnByStellarEffects.Add(n.GetValue("body").Trim());
                        if (SkyGate.LensCovered(n.GetValue("hideBody"))) coveredByStellarEffects.Add(n.GetValue("body").Trim());
                    }
        }

        // Configs/StellarEffects.cfg switches Singularity's own disk off where StellarEffects draws one (a config
        // cannot tell which system it is on). Where StellarEffects cannot draw, those disks have to come back.
        void FindDarkDisks()
        {
            disksToRestore.Clear();
            if (!StellarEffectsInstalled() || StellarEffectsCanDraw()) return;
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("STELLAREFFECTS_BLACKHOLE"))
                if (n.HasValue("body") && SkyMath.DiskIsOurs(settings.Body, n.GetValue("body").Trim()))
                    disksToRestore.Add(new DarkDisk { Body = n.GetValue("body").Trim() });
            Debug.Log("[PhoenixSky] StellarEffects cannot draw on this machine (its shaders are built for Windows): drawing without it");
        }

        void RestoreDisks()
        {
            if (disksToRestore.Count == 0 || Time.realtimeSinceStartup < nextDiskCheck) return;
            nextDiskCheck = Time.realtimeSinceStartup + 2f;
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (DarkDisk disk in disksToRestore)
            {
                if (disk.Lit != null) continue;
                string name = disk.Body;
                CelestialBody b = FlightGlobals.Bodies.Find(x => x.bodyName == name);
                if (b == null || b.scaledBody == null) continue;
                foreach (MonoBehaviour c in b.scaledBody.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (c == null || c.GetType().Name != "SingularityObject") continue;
                    disk.Lit = c;
                    try
                    {
                        FieldInfo use = c.GetType().GetField("useAccretionDisk", Any);
                        MethodInfo configure = c.GetType().GetMethod("ConfigureAccretionDisk", Any, null, Type.EmptyTypes, null);
                        if (use == null || configure == null) Debug.LogWarning("[PhoenixSky] this Singularity has no way to switch a disk on");
                        else if (!(bool)use.GetValue(c))
                        {
                            use.SetValue(c, true);
                            configure.Invoke(c, null);
                            Debug.Log("[PhoenixSky] Singularity's disk switched back on for " + name);
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[PhoenixSky] could not switch on the disk of " + name + ": " + e.Message);
                    }
                    break;
                }
            }
        }

        // The star's own face over the game's ball, once the disk is big enough to see. Returns how much of it shows.
        float Face(StarLook star, Camera cam, Vec3d rel, double distance, float day)
        {
            CelestialBody s = star.Found;
            GlowStyle g = star.Glow;
            star.Shaded = false;
            if (star.Look == "hole" || drawnByStellarEffects.Contains(star.Body)) return 0f;
            double angle = Math.Asin(Math.Min(1.0, s.Radius / distance));
            float shows = (float)SkyShapes.Smooth(0.0012, 0.0025, angle);      // smaller than that it is only a point
            if (!(shows > 0f)) return 0f;
            Vec3d pole = V(Pole(g));
            Rgba colour = new Rgba(star.Colour.r, star.Colour.g, star.Colour.b, 1f);
            double now = Time.realtimeSinceStartup;
            float air = shows * day;                   // what glows off the face is dimmed by a day sky
            // from afar it dazzles, and its own light burns its face out: as much as it may glare in the lens
            double dazzle = SkyFlare.Dazzle(View(cam).Looks(s.Radius, distance), debugMode == 7 ? 0 : settings.FlareLight);

            // no face to draw: the ball is the game's own, and all there is to do is burn that out
            if (!settings.Surfaces || g.Surface == SkySurface.None || star.Look == "pulsar")
            {
                SkySurface.Glare(spots, rel, pole, s.Radius, g, false, colour, now, shows, dazzle);
                return 0f;
            }

            // the shader draws the face, the light over its edge and the corona in one; the arches and flares go over it
            if (settings.StarShaders && starShaders.Ready)
            {
                float corona = debugMode == 7 ? 0f : Mathf.Clamp01(CoronaStrength(star, distance, day));
                Pulled(star);
                if (StarImpostor.Fill(starNumbers, rel, V(Planetarium.Rotation * new Vector3d(0, 1, 0)), pole, s.Radius, g, colour, now, shows,
                                      corona, dazzle)
                    && starShaders.Draw(starNumbers, proxyRadius, eyeAt, eyeLayer))
                {
                    star.Shaded = true;
                    star.Faced = true;
                    if (debugMode != 7 && air > 0.01f)
                    {
                        float over = (float)(settings.CoronaLight * air);
                        SkyActivity.Arches(coronaLoops, rel, pole, s.Radius, g, colour, now, over);
                        StarBuild.GasRing(coronaLoops, rel, pole, s.Radius, g.Seed, colour, now, over * g.GasRing);
                        SkyActivity.Flares(coronaLoops, rel, pole, s.Radius, g, colour, now, over);
                    }
                    return shows;
                }
            }

            SkySurface.Ball(FaceLayer(g.Surface), rel, pole, s.Radius, g, colour, now, shows);
            SkyActivity.Boil(NetworkLayer(), rel, pole, s.Radius, g, colour, now, shows);
            SkySurface.Spots(spots, rel, pole, s.Radius, g, colour, now, shows);
            SkySurface.Glare(spots, rel, pole, s.Radius, g, true, colour, now, shows, dazzle);
            if (debugMode != 7 && air > 0.01f)
            {
                float glow = (float)(settings.CoronaLight * air);
                SkyActivity.Halo(rim, rel, s.Radius, g, colour, now, glow);
                SkyActivity.Fringe(rim, rel, s.Radius, g, colour, now, glow);
                SkyActivity.Arches(coronaLoops, rel, pole, s.Radius, g, colour, now, glow);
                StarBuild.GasRing(coronaLoops, rel, pole, s.Radius, g.Seed, colour, now, glow * g.GasRing);
                SkyActivity.Flares(coronaLoops, rel, pole, s.Radius, g, colour, now, glow);
            }
            return shows;
        }

        // The way to the star that draws this one out of round, as both stand now.
        static void Pulled(StarLook star)
        {
            GlowStyle g = star.Glow;
            if (!(g.Pull > 0) || g.PulledBy == null) return;
            if (star.PulledBy == null)
            {
                if (Time.realtimeSinceStartup < star.NextPullerSearch) return;
                star.NextPullerSearch = Time.realtimeSinceStartup + 5f;
                star.PulledBy = FlightGlobals.Bodies.Find(b => b.bodyName == g.PulledBy);
                if (star.PulledBy == null) return;
            }
            g.PulledTo = V((star.PulledBy.position - star.Found.position).normalized);
        }

        // The pictures of the faces, and of the network over them, are large (some 45 MB of video memory) and the star
        // shader draws without any: each is read the first time a star has to be drawn the other way.
        SkyLayer FaceLayer(int surface)
        {
            SkyLayer face = faces[surface];
            if (!face.HasPicture) face.Paint(SkyArt.Surface(StarPicture(SkySurface.Textures[surface])));
            return face;
        }

        SkyLayer NetworkLayer()
        {
            if (!boil.HasPicture) boil.Paint(SkyArt.Network(StarPicture("Flecks")));
            return boil;
        }

        static string StarPicture(string name)
        {
            return KSPUtil.ApplicationRootPath + "GameData/PhoenixA/Textures/PluginData/Stars/" + name + ".png";
        }

        // A magnetar has no face to speak of: its field and beams are what there is to see. After Glows: where the shader has drawn the
        // light round it, the ball needs none on top. It is all but white by itself, and the rings of that light showed on it as thin circles.
        void Magnetar(StarLook star, Vec3d rel, double distance, float day)
        {
            CelestialBody s = star.Found;
            if (star.Look != "pulsar" || debugMode == 7 || drawnByStellarEffects.Contains(star.Body)) return;
            float shows = (float)(settings.CoronaLight * day * SkyShapes.Smooth(0.004, 0.02, Math.Asin(Math.Min(1.0, 40 * s.Radius / distance))));
            if (!(shows > 0.01f)) return;
            Rgba colour = new Rgba(star.Colour.r, star.Colour.g, star.Colour.b, 1f);
            double now = Time.realtimeSinceStartup;
            if (!star.Shaded) SkyActivity.Halo(rim, rel, s.Radius, star.Glow, colour, now, shows);
            SkyActivity.Magnet(starGas, coronaLoops, rel, V(Pole(star.Glow)), V(Planetarium.Rotation * new Vector3d(1, 0, 0)), s.Radius,
                               star.Glow, colour, now, shows);
        }

        // Close pairs: the gas passing between the two stars, once they stand apart on screen.
        void Pair(StarLook star, Camera cam, Vector3d camWorld, Vec3d rel, float day)
        {
            string other = star.ShockWith ?? star.Feeds;
            if (other == null || debugMode == 7) return;
            if (star.Partner == null)
            {
                if (Time.realtimeSinceStartup < star.NextPartnerSearch) return;
                star.NextPartnerSearch = Time.realtimeSinceStartup + 5f;
                star.Partner = FlightGlobals.Bodies.Find(b => b.bodyName == other);
                if (star.Partner == null) return;
            }
            Vec3d there = Seen(star.Partner, cam, camWorld);
            double apart = (there - rel).Length, away = Math.Max(rel.Length, there.Length);
            float shows = (float)(settings.CoronaLight * day * SkyShapes.Smooth(0.008, 0.035, apart / away));
            if (!(shows > 0.01f)) return;
            Rgba colour = new Rgba(star.Colour.r, star.Colour.g, star.Colour.b, 1f);
            double now = Time.realtimeSinceStartup;
            if (star.ShockWith != null) SkyActivity.Shock(bowShell, coronaLoops, there, star.Partner.Radius, rel, star.Found.Radius, colour, now, shows);
            else if (star.Found.orbit != null)
            {
                // the way it goes round its partner: the stream bends off that way
                double ut = Planetarium.GetUniversalTime();
                Vector3d moved = star.Found.orbit.getPositionAtUT(ut + 30) - star.Found.orbit.getPositionAtUT(ut);
                SkyStream.Draw(streamGas, streamStreaks, streamDisk, rel, there, star.Found.Radius, V(moved), colour, now, shows);
                if (!star.Shaded) starShaders.Plain(rel, star.Found.Radius);
            }
        }

        // A star's axis leans a little, each its own way; KSP turns its world frame, so the axis turns with it.
        static Vector3d Pole(GlowStyle g)
        {
            double heading = (g.Seed % 360) * Math.PI / 180;
            return (Planetarium.Rotation * new Vector3d(0.28 * Math.Cos(heading), 1, 0.28 * Math.Sin(heading)).normalized).normalized;
        }

        // The wind a star blows, once it spreads wide enough on screen to be seen.
        void Wind(StarLook star, Vec3d rel, double distance, float day)
        {
            CelestialBody s = star.Found;
            GlowStyle g = star.Glow;
            if (star.Look == "hole" || star.Look == "cloud" || !(g.Wind > 0)) return;
            double spread = Math.Asin(Math.Min(1.0, g.WindReach * s.Radius / distance));
            float shows = (float)(settings.WindLight * day * SkyShapes.Smooth(0.008, 0.04, spread));
            if (!(shows > 0.01f)) return;
            SkyWind.Draw(windStreaks, windPuffs, rel, V(Pole(g)), V(Planetarium.Rotation * new Vector3d(1, 0, 0)), s.Radius, g,
                         new Rgba(star.Colour.r, star.Colour.g, star.Colour.b, 1f), Time.realtimeSinceStartup, shows);
        }

        // The wormholes: from far off a beating point, close to the surround of the mouth.
        void Gates(Camera cam, Vector3d camWorld, float day)
        {
            Vec3d north = V(Planetarium.Rotation * new Vector3d(0, 1, 0));
            double seconds = Time.realtimeSinceStartup;
            float light = settings.GateLight * day;
            foreach (GateLook gate in settings.Gates)
            {
                if (gate.Found == null)
                {
                    if (Time.realtimeSinceStartup < gate.NextSearch) continue;
                    gate.NextSearch = Time.realtimeSinceStartup + 5f;
                    gate.Found = FlightGlobals.Bodies.Find(b => b.bodyName == gate.Body);
                    if (gate.Found == null) continue;
                }
                Vec3d rel = Seen(gate.Found, cam, camWorld);
                double distance = rel.Length;
                if (double.IsNaN(distance) || double.IsInfinity(distance) || !(distance > 1000)) continue;

                double angle = Math.Asin(Math.Min(1.0, gate.Throat / distance));
                float near = (float)(light * SkyShapes.Smooth(0.0015, 0.006, angle));
                float far = (float)(light * SkyGate.BeaconShows(angle, distance));
                if (!(near > 0.01f) && !(far > 0.01f)) continue;
                Rgba colour = new Rgba(gate.Colour.r, gate.Colour.g, gate.Colour.b, 1f);
                Vec3d right, up;
                SkyShapes.Facing(rel, north, out right, out up);
                if (far > 0.01f) SkyGate.Beacon(gateGlint, gateSpikes, rel, right, up, gate.Seed, colour, seconds, far);
                if (!(near > 0.01f)) continue;
                double k = SkyGate.DepthScale(distance, gate.Lens, 3 * cam.nearClipPlane * SkyMath.MetresPerScaledUnit);
                SkyGate.Draw(gateLayers, rel * k, right, up, gate.Throat * k, gate.Seed, colour, seconds, near);
                if (!gate.Said)
                {
                    gate.Said = true;
                    Debug.Log(string.Format(CultureInfo.InvariantCulture, "[PhoenixSky] wormhole {0} at {1:G3} m", gate.Body, distance));
                }
            }
        }

        // how far out that entry draws a jet, in metres: ours starts where it ends (0: it draws none)
        double JetReach(ConfigNode hole)
        {
            if (hole == null || !hole.HasValue("jets") || hole.GetValue("jets").Trim().ToLowerInvariant() != "true") return 0;
            double radii;
            if (!hole.HasValue("jetLength") || !double.TryParse(hole.GetValue("jetLength"), NumberStyles.Float, CultureInfo.InvariantCulture, out radii)) return 0;
            return radii * settings.HorizonRadius;
        }

        void OnDestroy()
        {
            Camera.onPreCull -= BeforeCamera;
            if (frontPass != null) frontPass.Detach();
            if (lensSight != null) lensSight.Restore();
        }

        // Ours replace the mod's jet on these: only where it draws the hole, and only while its own jet is off.
        void FindSmallJets()
        {
            foreach (SmallJet j in settings.SmallJets)
            {
                ConfigNode hole = StellarEffectsHole(j.Body);
                if (hole == null || (hole.HasValue("jets") && hole.GetValue("jets").Trim().ToLowerInvariant() == "true")) continue;
                Vector3d normal = new Vector3d(0, 1, 0);
                string[] c = hole.HasValue("normal") ? hole.GetValue("normal").Split(new[] { ',' }) : new string[0];
                double x, y, z;
                if (c.Length >= 3 && double.TryParse(c[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                    && double.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                    && double.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z)
                    && x * x + y * y + z * z > 0)
                    normal = new Vector3d(x, y, z).normalized;
                j.Normal = normal;
                Vector3d across = Vector3d.Cross(normal, Math.Abs(normal.z) < 0.9 ? new Vector3d(0, 0, 1) : new Vector3d(1, 0, 0));
                j.Across = across.normalized;
                smallJets.Add(j);
            }
        }

        void Setup(double otherJetReach)
        {
            Shader add = FindShader("KSP/Particles/Additive", "Legacy Shaders/Particles/Additive", "Particles/Additive", "Sprites/Default");
            Shader blend = FindShader("KSP/Particles/Alpha Blended", "Legacy Shaders/Particles/Alpha Blended", "Particles/Alpha Blended", "Sprites/Default");
            Debug.Log("[PhoenixSky] shaders: " + add.name + " / " + blend.name);

            Texture2D glow = SkyArt.Glow(), beam = SkyArt.Beam(), lobe = SkyArt.Lobe(), white = SkyArt.White();
            Texture2D sheathArt = SkyArt.Sheath(), jetLobe = SkyArt.JetLobe();
            Texture2D disk = SkyArt.Disk(KSPUtil.ApplicationRootPath + "GameData/PhoenixA/Textures/PluginData/AccretionDisk.png");

            Transform t = transform;
            // queues sit after opaque bodies (so planets hide the sky), before Singularity at 2501 (so its
            // lensing bends the jets) and before atmospheres (so air dims it)
            halo = new SkyLayer(t, "galaxy", add, glow, 2470);
            filaments = new SkyLayer(t, "filaments", add, lobe, 2472);
            lobes = new SkyLayer(t, "lobes", add, jetLobe, 2474);
            hotSpots = new SkyLayer(t, "hot spots", add, glow, 2475);
            diskFar = new SkyLayer(t, "disk far", add, disk, 2481);
            arc = new SkyLayer(t, "lensed arc", add, disk, 2482);
            shadow = new SkyLayer(t, "shadow", blend, white, 2483);
            ring = new SkyLayer(t, "photon ring", add, white, 2484);
            diskNear = new SkyLayer(t, "disk near", add, disk, 2485);
            // (these only add light: in which order makes no difference)
            jetGlow = new SkyLayer(t, "jet glow", add, sheathArt, 2486);
            jetCore = new SkyLayer(t, "jet core", add, beam, 2486);
            core = new SkyLayer(t, "core", add, glow, 2486);
            jetKnots = new SkyLayer(t, "jet knots", add, glow, 2486);
            clouds = Gas(t, "star clouds", add, lobe);
            Texture2D point = SkyArt.Point();
            galaxyArt = new SkyLayer(t, "galaxy body", add, SkyArt.Galaxy(), 2471);
            sparks = new SkyLayer(t, "globular clusters", add, point, 2471);
            fieldLayer = new SkyLayer(t, "star field", add, point, 2473);
            field = new StarField(settings.HorizonRadius, 4111);
            Texture2D rays = SkyArt.Rays(), wisp = SkyArt.Wisp();
            // Star faces cover the game's plain ball: after the jets (a star hides those), under the coronas. The star shader has the
            // queues from StarOrder.First to StarOrder.Front, and the gas behind each star goes in between. These are for a star it does
            // not draw: their pictures come later (see FaceLayer and NetworkLayer)
            for (int i = 1; i < faces.Length; i++)
                faces[i] = new SkyLayer(t, "star face " + SkySurface.Textures[i], blend, null, 2493);
            spots = new SkyLayer(t, "star spots", blend, white, 2495);
            boil = new SkyLayer(t, "star network", add, null, 2494);
            rim = Gas(t, "star limb", add, white);
            coronaRays = Gas(t, "corona rays", add, rays);
            coronaWisps = Gas(t, "corona wisps", add, wisp);
            coronaLoops = Gas(t, "corona loops", add, glow);
            glints = Gas(t, "stars", add, glow);
            Texture2D needle = SkyArt.Needle(), star = SkyArt.Star();
            windStreaks = Gas(t, "solar wind", add, glow);
            windPuffs = Gas(t, "eruptions", add, SkyArt.Puff());
            Texture2D fibre = SkyArt.Fibre();
            starGas = Gas(t, "star gas", add, fibre);
            // A stream between two stars goes over all that, one kind of it after another: the disk and the falling gas hide what is behind
            // them, the streaks on the disk are light. Behind a star all of it is light: gas is painted there in one turn, in no order, and
            // after the star's own light, which nothing behind it may cover.
            streamDisk = new SkyLayer(t, "stream disk", blend, glow, StarOrder.Front + 1, false, true, add);
            streamStreaks = new SkyLayer(t, "stream streaks", add, wisp, StarOrder.Front + 2, false, true);
            streamGas = new SkyLayer(t, "stream gas", blend, fibre, StarOrder.Front + 3, false, true, add);
            bowShell = Gas(t, "bow shock", add, SkyArt.Shell());
            // wormholes are drawn after the lens has done its work, or they would be bent into it
            gateLight = new SkyLayer(t, "gate light", add, white, 2600, true);
            gateFlow = new SkyLayer(t, "gate arms", add, wisp, 2600, true);
            gateMotes = new SkyLayer(t, "gate sparks", add, glow, 2600, true);
            gateGlint = new SkyLayer(t, "gate beacons", add, glow, 2600, true);
            gateSpikes = new SkyLayer(t, "gate beacon spikes", add, star, 2600, true);
            gateLayers = new GateLayers { Light = gateLight, Flow = gateFlow, Motes = gateMotes };
            meteors = Gas(t, "meteors", add, glow);
            // the rush through a wormhole: over the whole scaled picture and the gate's own lens, so behind the craft that is flying it
            transitStreaks = new SkyLayer(t, "gate transit", add, glow, 4000, true);
            transitGlow = new SkyLayer(t, "gate transit light", add, glow, 4000, true);
            spikes = new SkyLayer(t, "star spikes", add, star, 2500);       // made in the eye: over everything
            nearRing = new SkyLayer(t, "front photon ring", add, white, 2493, true);
            nearRays = new SkyLayer(t, "front corona rays", add, rays, 2494, true);
            nearWisps = new SkyLayer(t, "front corona wisps", add, wisp, 2494, true);
            nearGlow = new SkyLayer(t, "front corona glow", add, glow, 2494, true);
            SkyLayer[] jetsInFront = {
                new SkyLayer(t, "front lobes", add, jetLobe, 2474, true), new SkyLayer(t, "front hot spots", add, glow, 2475, true),
                new SkyLayer(t, "front jet glow", add, sheathArt, 2490, true), new SkyLayer(t, "front jet core", add, beam, 2491, true) };
            front = new SkyLayers { Lobes = jetsInFront[0], HotSpots = jetsInFront[1], JetGlow = jetsInFront[2], JetCore = jetsInFront[3] };

            // lens flares go over everything in the scaled picture, last of all: they are made in the camera, so a wormhole's lens
            // must not show them a second time
            Texture2D[] lensArt = { glow, needle, SkyArt.Hex(), SkyArt.Disc(), SkyArt.RingGhost(), SkyArt.Burst() };
            string[] lensName = { "glare", "streaks", "hexagons", "discs", "rings", "rays" };
            SkyLayer[] sheets = flareSheets = new SkyLayer[lensArt.Length];
            for (int i = 0; i < lensArt.Length; i++) sheets[i] = new SkyLayer(t, "flare " + lensName[i], add, lensArt[i], 4000, true);
            flat = new FlareLayers { Glow = sheets[0], Needle = sheets[1], Hex = sheets[2], Disc = sheets[3], Ring = sheets[4], Burst = sheets[5] };
            holeGlow = GlowStyles.For("hole", settings.Body);
            if (settings.StarShaders) StarShaderPool.Load();
            starShaders = new StarShaderPool(t);
            // where the shader cannot run the plain faces are the only ones: read them now, not on the way to a star
            if (settings.Surfaces && !(settings.StarShaders && starShaders.Ready))
            {
                for (int i = 1; i < faces.Length; i++) FaceLayer(i);
                NetworkLayer();
            }
            if (settings.SaveLensMemory) lensMemory = new LensMemory(PackLenses());

            List<SkyLayer> painted = new List<SkyLayer>(jetsInFront) { nearRing, nearRays, nearWisps, nearGlow };
            lateSky = painted.ToArray();
            painted.AddRange(new[] { gateFlow, gateLight, gateMotes, gateGlint, gateSpikes });
            painted.AddRange(sheets);
            painted.Add(transitStreaks);
            painted.Add(transitGlow);
            inFront = painted.ToArray();
            frontPass = new FrontPass();
            List<SkyLayer> every = new List<SkyLayer> { halo, filaments, lobes, hotSpots, diskFar, arc, shadow, ring, diskNear, jetGlow, jetCore,
                core, jetKnots, clouds, coronaRays, coronaWisps, coronaLoops, glints, spikes, galaxyArt, sparks, windStreaks, windPuffs, starGas,
                bowShell, streamDisk, streamStreaks, streamGas };
            for (int i = 1; i < faces.Length; i++) every.Add(faces[i]);
            every.Add(spots);
            every.Add(boil);
            every.Add(rim);
            LensLayers(t, every, add, blend, disk, glow, white);
            every.Add(meteors);
            every.AddRange(inFront);
            all = every.ToArray();

            layers = new SkyLayers
            {
                Halo = halo, Filaments = filaments, Lobes = lobes, HotSpots = hotSpots, DiskFar = diskFar, Arc = arc,
                Shadow = shadow, Ring = ring, DiskNear = diskNear, JetGlow = jetGlow, JetCore = jetCore, Core = core,
                Spikes = spikes, Glints = glints, GalaxyArt = galaxyArt, Sparks = sparks, Knots = jetKnots
            };
            SkyLook look = settings.Look();
            look.NearHandover = otherJetReach;
            shapes = new SkyShapes(look);
        }

        // gas: painted over the stars it is before, and before the faces of those it is behind (StarOrder)
        static SkyLayer Gas(Transform t, string name, Shader shader, Texture2D texture)
        {
            return new SkyLayer(t, name, shader, texture, StarOrder.Front, false, true);
        }

        // What the lenses are shown of the sky from all round their middle: these layers and the star field, in the order of their
        // queues, with the stars' faces (StarShaderPool) where theirs is. And a black hole of our own, for StellarEffects paints
        // its one only for the game's camera: after the far half of the jets, which it hides, and before the near one.
        void LensLayers(Transform t, List<SkyLayer> every, Shader add, Shader blend, Texture2D disk, Texture2D glow, Texture2D white)
        {
            List<SkyLayer> sky = new List<SkyLayer>(every) { fieldLayer }, order = new List<SkyLayer>(sky);
            sky.Sort((a, b) => a.Queue != b.Queue ? a.Queue.CompareTo(b.Queue) : order.IndexOf(a).CompareTo(order.IndexOf(b)));
            SkyLayer[] own = {
                new SkyLayer(t, "lens hole glow", add, glow, 2480, true), new SkyLayer(t, "lens disk far", add, disk, 2481, true),
                new SkyLayer(t, "lens hole arc", add, disk, 2482, true), new SkyLayer(t, "lens hole shadow", blend, white, 2483, true),
                new SkyLayer(t, "lens photon ring", add, white, 2484, true), new SkyLayer(t, "lens disk near", add, disk, 2485, true) };
            lensHole = new SkyLayers { Halo = own[0], DiskFar = own[1], Arc = own[2], Shadow = own[3], Ring = own[4], DiskNear = own[5] };
            List<SkyLayer> under = sky.FindAll(l => l.Queue < StarOrder.First);
            under.AddRange(own);
            lensSky = under.ToArray();
            lensOver = sky.FindAll(l => l.Queue >= StarOrder.First).ToArray();
            every.AddRange(own);
        }

        // the Singularity lenses that are this pack's: all but Phoenix A's, which is seen from very far and handled apart
        static List<string> PackLenses()
        {
            List<string> names = new List<string>();
            foreach (ConfigNode s in GameDatabase.Instance.GetConfigNodes("Singularity"))
                foreach (ConfigNode o in s.GetNodes("Singularity_object"))
                {
                    string name = o.GetValue("name");
                    if (name != null && name.StartsWith("PHA_", StringComparison.Ordinal)) names.Add(name);
                }
            return names;
        }

        void FitLensesToThisComputer()
        {
            int graphics = SystemInfo.graphicsMemorySize, system = SystemInfo.systemMemorySize;
            int size = SkyGate.LensMapSize(settings.LensQuality, graphics, system);
            if (size > 0 && LensMemory.Shrink(size))
                Debug.Log("[PhoenixSky] Singularity's lens maps made " + size + " pixels for this computer (graphics memory "
                    + graphics + " MB, memory " + system + " MB); lensQuality = high in PhoenixA/Configs/Sky.cfg keeps them full size");
        }

        internal static Shader FindShader(params string[] names)
        {
            foreach (string n in names)
            {
                Shader s = Shader.Find(n);
                if (s != null) return s;
            }
            throw new InvalidOperationException("no usable shader among " + string.Join(", ", names));
        }

        internal static bool SceneHasSky()
        {
            GameScenes s = HighLogic.LoadedScene;
            return s == GameScenes.FLIGHT || s == GameScenes.SPACECENTER || s == GameScenes.TRACKSTATION;
        }

        internal static bool IsScaledCamera(Camera cam)
        {
            if (ScaledCamera.Instance != null && cam == ScaledCamera.Instance.cam) return true;
            return PlanetariumCamera.fetch != null && cam == PlanetariumCamera.Camera;
        }

        // Ctrl+Shift+F10 steps through these. It exists to answer "is that thing on screen ours?" in seconds.
        static readonly string[] DebugModes =
        {
            "everything", "nothing (all Phoenix Sky drawing off)", "no stand-in black hole", "no jets", "no filaments", "no stars", "no Unity prefabs", "no coronas or lens flares", "no solar wind, bow shocks, meteors or wormhole effects"
        };
        int debugMode;
        internal static bool AllOff { get; private set; }     // debug mode 1, for what draws beside this

        // A craft that leaves one gate's reach and is at once in another's has been through the wormhole.
        void WatchForTransit()
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT)
            {
                gateWatch = new GateWatch();
                transitAt = -1f;
                return;
            }
            Vessel v = FlightGlobals.ActiveVessel;
            if (v == null || v.mainBody == null) return;
            string at = v.mainBody.bodyName;
            foreach (GateLook gate in settings.Gates)
            {
                if (gate.Body != at) continue;
                if (gateWatch.Seen(v.id.ToString(), at, Time.realtimeSinceStartup))
                {
                    transitAt = Time.realtimeSinceStartup;
                    transitColour = new Rgba(gate.Colour.r, gate.Colour.g, gate.Colour.b, 1f);
                    Debug.Log("[PhoenixSky] through a wormhole to " + at);
                }
                return;
            }
        }

        void Update()
        {
            if (ready && !SceneHasSky()) HideAll();
            if (ready) WatchForTransit();
            bool control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            // only where the sky exists: ScreenMessages has no instance in the menus
            if (ready && SceneHasSky() && control && shift && Input.GetKeyDown(KeyCode.F10))
            {
                debugMode = (debugMode + 1) % DebugModes.Length;
                AllOff = debugMode == 1;
                string text = "Phoenix Sky shows: " + DebugModes[debugMode];
                Debug.Log("[PhoenixSky] " + text);
                ScreenMessages.PostScreenMessage(text, 4f, ScreenMessageStyle.UPPER_CENTER);
            }
        }

        void HideAll()
        {
            decor.Hide();
            foreach (SkyLayer l in all) l.Hide();
            fieldLayer.Hide();
            starShaders.Hide();
            frontPass.Clear();
            if (lensSight != null) lensSight.Clear();
            standingIn = false;
            // not where there is none: looking in vain in the editor would have the next flight's looked for too seldom
            if (lensHiddenByUs && lens != null) SyncLens(new Vec3d(), false);
        }

        void BeforeCamera(Camera cam)
        {
            if (!ready || cam == null || (lensSight != null && lensSight.Taking(cam)) || !SceneHasSky() || !IsScaledCamera(cam)) return;
            try
            {
                // only once our system is really there: with it missing (a mod it needs is absent, or the planet load
                // failed) this plugin has no business changing Kerbol
                if (body != null) DimKerbol(cam);
                // Singularity draws its lens maps for this camera and no other
                forLenses = ScaledCamera.Instance != null && cam == ScaledCamera.Instance.cam;
                if (lensMemory != null && forLenses) lensMemory.Update(cam);
                if (debugMode == 1)
                {
                    HideAll();
                    if (lensSight != null) lensSight.Restore();
                }
                else
                {
                    if (lensSight != null && forLenses) lensSight.Look(cam);
                    Draw(cam);
                }
                errors.Succeeded();
            }
            catch (Exception e)
            {
                // one bad frame (a scene change, an object destroyed under us) must not switch the sky off for the whole session
                bool carryOn = errors.Failed();
                if (errors.Run <= 3) Debug.LogError("[PhoenixSky] error while drawing (" + errors.Run + "): " + e);
                try { HideAll(); } catch (Exception) { }
                if (!carryOn)
                {
                    ready = false;
                    Debug.LogError("[PhoenixSky] stopped drawing after " + errors.Run + " errors in a row");
                    // nothing looks after these any more: gates far off would stay without their lens, and Kerbol dim
                    try { if (lensMemory != null) lensMemory.Restore(); if (lensSight != null) lensSight.Restore(); dimmer.Restore(); } catch (Exception) { }
                }
            }
        }

        static Vec3d V(Vector3d v) { return new Vec3d(v.x, v.y, v.z); }

        // From the camera to a body, in metres, as the renderer will show it: both ends in scaled space.
        static Vec3d Seen(CelestialBody b, Camera cam, Vector3d camWorld)
        {
            if (b.scaledBody == null) return V(b.position - camWorld);
            Vector3 drawn = b.scaledBody.transform.position, eye = cam.transform.position;
            return SkyMath.FromCamera(new Vec3d(drawn.x, drawn.y, drawn.z), new Vec3d(eye.x, eye.y, eye.z), ScaledSpace.ScaleFactor);
        }

        // how much of Kerbol's flare to keep from where this camera is
        void DimKerbol(Camera cam)
        {
            CelestialBody kerbol = Worlds.Kerbol();
            if (!settings.DimKerbol || kerbol == null) return;
            double distance = Seen(kerbol, cam, ScaledSpace.ScaledToLocalSpace(cam.transform.position)).Length;
            // debug mode 1 switches everything of ours off, this too
            kerbolKept = debugMode == 1 ? 1f : (float)SkyMath.FarFade(distance, settings.KerbolFadeStart, settings.KerbolFadeEnd);
            dimmer.Apply(cam, kerbol, kerbolKept);
        }

        void SmallJets(Camera cam, Vector3d camWorld, double seconds, float day)
        {
            foreach (SmallJet j in smallJets)
            {
                if (j.Found == null)
                {
                    if (Time.realtimeSinceStartup < j.NextSearch) continue;
                    j.NextSearch = Time.realtimeSinceStartup + 5f;
                    j.Found = FlightGlobals.Bodies.Find(b => b.bodyName == j.Body);
                    if (j.Found == null) continue;
                }
                CelestialBody hole = j.Found;
                Vec3d rel = Seen(hole, cam, camWorld);
                double distance = rel.Length, length = j.Radii * hole.Radius;
                if (!SkyMath.SkyShows(distance, hole.Radius)) continue;
                float shows = (float)SkyShapes.Smooth(0.01, 0.04, length / distance) * day;     // not until it spans a degree or two
                if (shows <= 0f) continue;
                if (j.Shapes == null)
                    j.Shapes = new SkyShapes(new SkyLook
                    {
                        HorizonRadius = hole.Radius, NorthJet = length, SouthJet = length, Opening = settings.Opening,
                        Wobble = settings.Wobble, Collimation = 1e4 * hole.Radius, Lobes = false, ThinAngle = 0.35,
                        JetLight = settings.JetLight
                    });
                Vector3d axis = (Planetarium.Rotation * j.Normal).normalized, across = (Planetarium.Rotation * j.Across).normalized;
                j.Shapes.Jets(layers, rel, rel.Normalized, V(axis), V(across), seconds, shows, front);
            }
        }

        void Draw(Camera cam)
        {
            if (FlightGlobals.Bodies == null || Planetarium.fetch == null || Planetarium.fetch.Sun == null) return;
            if (body == null)
            {
                // without Singularity / KopernicusExpansion the body does not exist: look now and then, not every frame
                if (Time.realtimeSinceStartup < nextBodySearch) return;
                nextBodySearch = Time.realtimeSinceStartup + 5f;
                body = FlightGlobals.Bodies.Find(b => b.bodyName == settings.Body);
                if (body == null) return;
            }

            Vector3 scaledCamera = cam.transform.position;
            Vector3d camWorld = ScaledSpace.ScaledToLocalSpace(scaledCamera);
            Vec3d sight = V(body.position - Planetarium.fetch.Sun.position);
            Vec3d toBody = Seen(body, cam, camWorld);
            double distance = toBody.Length;
            if (!SkyMath.SkyShows(distance, settings.HorizonRadius))
            {
                HideAll();
                return;
            }

            double soi = body.sphereOfInfluence;
            float outside = Mathf.Clamp01((float)((distance - soi) / (2 * soi)));
            Vec3d toward = toBody.Normalized;                 // camera -> black hole
            double drawn = SkyMath.EffectiveDistance(distance, soi, settings.VirtualDistance);
            Vec3d hole = toward * drawn;

            Vec3d axis = SkyMath.JetAxis(sight, new Vec3d(0, 1, 0));
            Vec3d side = Vec3d.Cross(axis, sight.Normalized).Normalized;
            double radius = SkyMath.ProxyRadius(cam.farClipPlane);
            float day = (float)Daylight(camWorld, distance < soi);

            RestoreDisks();
            foreach (SkyLayer l in all) l.Begin(radius);

            double seconds = Time.realtimeSinceStartup;
            flares.Clear();
            CelestialBody air = AirBody();
            skyLight = air != null ? LightSourceOf(air, distance < soi) : null;
            if (outside > 0f) shapes.Galaxy(layers, hole, outside * day);
            // inside it, the crowd of stars round the hole and their unresolved light
            float inNucleus = debugMode == 5 ? 0f : settings.FieldLight * (1f - outside) * (float)SkyShapes.Smooth(0.45, 0.95, day);
            shapes.Nucleus(layers, hole, axis, inNucleus);
            if (debugMode != 4) shapes.Filaments(layers, hole, axis, side, sight.Normalized, day);
            standingIn = outside < 1f && debugMode != 2
                && SkyMath.StandInWanted(settings.StandIn,
                                         SkyMath.NeedsStandIn(distance, SkyShapes.LensRadii * settings.HorizonRadius, cam.farClipPlane),
                                         otherDrawsHole);
            // Where another mod paints the disk over the picture, what is in front of it is drawn after that. Only near
            // enough for the disk to cover anything, and not through air, which has to dim it like the rest.
            bool late = otherDrawsHole && !standingIn && distance < 50 * SkyShapes.DiskOuterRadii * settings.HorizonRadius
                        && !InAir(camWorld);
            if (debugMode != 3)
            {
                shapes.Jets(layers, hole, toward, axis, side, seconds, day, late ? front : null,
                            SkyShapes.ShowsThrough(Vec3d.Dot(axis, toward), distance / settings.HorizonRadius),
                            SkyShapes.InTheDisk(distance / settings.HorizonRadius));
                SmallJets(cam, camWorld, seconds, day);
                // the knots that were the ScaledDecorator jets prefab's: its setting and its debug step still rule them
                if (debugMode != 6 && settings.Decorator != "never") shapes.StreamingKnots(layers, hole, axis, side, seconds, day);
            }
            if (outside > 0f) shapes.Core(layers, hole, drawn, outside * day);
            if (standingIn) shapes.StandIn(layers, hole, toward, axis, side, seconds, day);
            else if (otherDrawsHole && outside < 1f && debugMode != 2 && forLenses && lensSight != null && lensSight.Round)
                shapes.StandIn(lensHole, hole, toward, axis, side, seconds, day);
            // a Kerbol dimmed by distance is still a star: a small faint one
            if (debugMode != 5 && kerbolKept < 1f && Worlds.Kerbol() != null)
            {
                Vec3d sun = Seen(Worlds.Kerbol(), cam, camWorld), right, up;
                SkyShapes.Facing(sun, out right, out up);
                SkyShapes.StarSprite(layers, sun, right, up, 0.0014, 0, new Rgba(1f, 0.93f, 0.76f, 1f), 0.6f * (1f - kerbolKept) * day);
            }
            // from outside the nucleus its stars are lost in the core's glare
            proxyRadius = radius;
            eyeAt = scaledCamera;
            eyeLayer = SkyMath.SkyLayerFor(cam.cullingMask);
            starShaders.Begin();
            if (debugMode != 5) Stars(cam, camWorld, axis, outside, day);
            starShaders.End();
            if (debugMode != 8)
            {
                Gates(cam, camWorld, day);
                Meteors(cam, camWorld);
                Transit(cam);
            }
            if (debugMode != 7)
            {
                // Phoenix A flares gently from outside the nucleus, and more as you close in on it
                double close = 0.6 * SkyShapes.Smooth(0.002, 0.05, 20 * settings.HorizonRadius / distance);
                double flare = settings.FlareLight * day * (close + (0.3 - close) * outside);
                HoleGlows(cam, camWorld, body, hole, axis, settings.HorizonRadius, holeGlow, new Rgba(0.68f, 0.68f, 1f, 1f),
                          flare, late, day);
                DrawFlares(cam, camWorld);
            }

            int unityLayer = SkyMath.SkyLayerFor(cam.cullingMask);
            Field(scaledCamera, toBody * -1, axis, side, sight.Normalized, radius, inNucleus, unityLayer);
            foreach (SkyLayer l in all) l.End(scaledCamera, unityLayer, starShaders.Order);
            frontPass.Draw(cam, inFront);
            if (lensSight != null && forLenses)
                lensSight.Fill(cam, lateSky, flareSheets, FlareDepth(cam) / SkyMath.MetresPerScaledUnit, lensSky, starShaders, lensOver, theirHole, body,
                               standingIn ? shadow : null, ShatteredWorld.LateGas());
            // Singularity's lens stays off while something else draws the hole, as it does while standing in
            SyncLens(axis, standingIn || (otherDrawsHole && outside < 1f && debugMode != 2));
            decor.Scan(body);
            if (debugMode != 6 && settings.Decorator != "never" && decor.Count > 0)
                decor.Place(scaledCamera, toward, radius * 0.9, drawn, settings.HorizonRadius, axis, side, unityLayer,
                            cam.farClipPlane, settings.NorthJet, settings.SouthJet, otherDrawsHole);
            else decor.Hide();

            // a line when something changes (and once a minute), so a recording and KSP.log can be lined up
            if (Time.realtimeSinceStartup >= nextStatusCheck)
            {
                nextStatusCheck = Time.realtimeSinceStartup + 5f;
                string focus = "-";
                if (PlanetariumCamera.fetch != null && PlanetariumCamera.fetch.target != null) focus = PlanetariumCamera.fetch.target.name;
                string nearest = "-";
                double nearestDistance = double.MaxValue, byPosition = 0;
                foreach (StarLook star in settings.Stars)
                {
                    if (star.Found == null) continue;
                    double d = Seen(star.Found, cam, camWorld).Length;
                    if (d < nearestDistance)
                    {
                        nearestDistance = d;
                        nearest = star.Body;
                        byPosition = (star.Found.position - camWorld).magnitude;
                    }
                }
                string what = HighLogic.LoadedScene + "|" + focus + "|" + debugMode + "|" + standingIn + "|" + nearest;
                // "by world position" far from the drawn distance is why a halo placed that way floated off its star
                if (SkyMath.StatusDue(Time.realtimeSinceStartup, lastStatusAt, what != lastStatusKey))
                {
                    lastStatusAt = Time.realtimeSinceStartup;
                    lastStatusKey = what;
                    Debug.Log(string.Format(CultureInfo.InvariantCulture,
                        "[PhoenixSky] status: {0}, distance {1:G3} m, drawn at {2:G3} m, outside {3:F2}, stand-in {4}, day {5:F2}, prefabs {6}, mode {7}, focus {8}, nearest star {9} at {10:G3} m (by world position {11:G3} m)",
                        HighLogic.LoadedScene, distance, drawn, outside, standingIn, day, decor.Count, debugMode, focus, nearest, nearestDistance, byPosition));
                }
            }

            if (loggedScene != HighLogic.LoadedScene)
            {
                loggedScene = HighLogic.LoadedScene;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[PhoenixSky] {0}: distance {1:G4} m, drawn at {2:G4} m, camera far plane {3:G4}, proxy radius {4:G4}, stand-in {5}, layer {6}, camera mask {7}",
                    loggedScene, distance, drawn, cam.farClipPlane, radius, standingIn, unityLayer, cam.cullingMask));
            }
        }

        // Meteors burning up in the night sky of the pack's own worlds.
        void Meteors(Camera cam, Vector3d camWorld)
        {
            CelestialBody air = AirBody();
            if (air == null || skyLight == null || !(settings.MeteorLight > 0) || !air.bodyName.StartsWith("PHA_", StringComparison.Ordinal)) return;
            Vector3d up = camWorld - air.position;
            double elevation = Vector3d.Dot((skyLight.position - camWorld).normalized, up.normalized);
            float shows = (float)(settings.MeteorLight * SkyMeteors.Night(elevation, up.magnitude - air.Radius, air.atmosphereDepth));
            if (!(shows > 0.01f)) return;
            // nearer than anything else in the scaled picture: they burn up in this world's own air
            double far = Math.Max(120000, 4 * cam.nearClipPlane * SkyMath.MetresPerScaledUnit);
            SkyMeteors.Draw(meteors, V(up), far, GlowStyles.SeedOf(air.bodyName), Time.realtimeSinceStartup, shows);
        }

        void Transit(Camera cam)
        {
            if (transitAt < 0f) return;
            double since = Time.realtimeSinceStartup - transitAt;
            if (since >= SkyTransit.Lasts) { transitAt = -1f; return; }
            // right before the camera: beside a gate its lens is nearer than where the flares are laid
            SkyTransit.Draw(transitStreaks, transitGlow, View(cam), transitColour, since, settings.GateLight,
                            3 * cam.nearClipPlane * SkyMath.MetresPerScaledUnit);
        }

        // A fast star ploughing through the gas round the black hole raises a bow ahead of it.
        void Bow(StarLook star, Vec3d rel, double distance, float day)
        {
            CelestialBody s = star.Found;
            GlowStyle g = star.Glow;
            if (star.Look == "hole" || (!(g.Wind > 0) && star.Look != "cloud") || s.referenceBody != body || s.orbit == null) return;
            double standoff = 0.55 * g.WindReach * s.Radius;
            double spread = Math.Asin(Math.Min(1.0, 3 * standoff / distance));
            // from inside it the sheet would fill the view
            float shows = (float)(settings.WindLight * day * SkyShapes.Smooth(0.008, 0.04, spread)
                                  * SkyShapes.Smooth(1.5, 5, distance / standoff));
            if (!(shows > 0.01f)) return;
            double ut = Planetarium.GetUniversalTime();
            Vector3d moved = s.orbit.getPositionAtUT(ut + 30) - s.orbit.getPositionAtUT(ut);
            shows *= (float)SkyActivity.BowStrength(moved.magnitude / 30);
            if (!(shows > 0.01f)) return;
            SkyActivity.Bow(starGas, bowShell, rel, V(moved), standoff, new Rgba(star.Colour.r, star.Colour.g, star.Colour.b, 1f),
                            Time.realtimeSinceStartup, shows);
        }

        // a lens flare waiting its turn: only the strongest few are drawn
        struct PendingFlare
        {
            public Vec3d At;
            public CelestialBody Body;
            public double Strength;
            public GlowStyle Style;
            public Rgba Colour;
            public double Radius;
        }

        const int MostFlares = 3;

        // how far in front of the camera a flare is laid: nearer than anything in the scaled picture
        static double FlareDepth(Camera cam)
        {
            return Math.Max(cam.nearClipPlane * 20.0, 100.0) * SkyMath.MetresPerScaledUnit;
        }

        static FlareView View(Camera cam)
        {
            Transform t = cam.transform;
            Vector3 f = t.forward, r = t.right, u = t.up;
            return new FlareView
            {
                Forward = new Vec3d(f.x, f.y, f.z), Right = new Vec3d(r.x, r.y, r.z), Up = new Vec3d(u.x, u.y, u.z),
                TanHalfHeight = Math.Tan(cam.fieldOfView * Math.PI / 360), Aspect = cam.aspect,
                Blinded = MapView.MapIsEnabled || HighLogic.LoadedScene == GameScenes.TRACKSTATION ? 1 : SkyFlare.FromACraft
            };
        }

        // how much of a source at "at" shows: planets, moons, stars and the black hole in front of it hide it
        double Visible(Camera cam, Vector3d camWorld, CelestialBody self, Vec3d at, double radius)
        {
            double distance = at.Length, visible = 1;
            double own = Math.Asin(Math.Min(1.0, radius / distance));
            Vec3d direction = at.Normalized;
            foreach (CelestialBody b in FlightGlobals.Bodies)
            {
                if (b == self) continue;
                Vec3d rel = Seen(b, cam, camWorld);
                double d = rel.Length;
                if (!(d > 0) || d >= distance) continue;
                double blocker = Math.Asin(Math.Min(1.0, Hides(b, rel, d, direction) / d));
                double apart = Math.Acos(Math.Max(-1.0, Math.Min(1.0, Vec3d.Dot(rel, direction) / d)));
                visible *= SkyFlare.Uncovered(apart, blocker, own);
                if (visible < 0.01) return 0;
            }
            return visible;
        }

        // How far from its middle a body hides what is behind it, on the side on which a line of sight passes it: the black hole out to its shadow, a
        // star out to the edge of the face painted over its ball.
        double Hides(CelestialBody b, Vec3d rel, double away, Vec3d direction)
        {
            if (b == body) return b.Radius * SkyShapes.ShadowRadii;
            if (b.Radius > 0.01 * away)              // of a smaller one no one could see the difference
                foreach (StarLook star in settings.Stars)
                    if (star.Found == b)
                        return star.Faced ? b.Radius * StarImpostor.Edge(star.Glow, rel, b.Radius, V(Pole(star.Glow)), direction) : b.Radius;
            return b.Radius;
        }

        // how much of a star's corona shows from here
        float CoronaStrength(StarLook star, double distance, float day)
        {
            CelestialBody s = star.Found;
            GlowStyle g = star.Glow;
            double flash = star.Look == "pulsar" ? 0.35 + 0.65 * SkyMath.Pulse(Time.realtimeSinceStartup) : 1;
            return (float)(settings.CoronaLight * day * flash
                           * SkyShapes.Smooth(0.003, 0.012, Math.Asin(Math.Min(1.0, g.Reach * s.Radius / distance)))
                           // inside the corona itself it would white out the view
                           * (0.4 + 0.6 * SkyShapes.Smooth(1.2, g.Reach, distance / s.Radius)));
        }

        // A star's own corona, once it is big enough to see, and its place in the queue for a lens flare.
        void Glows(StarLook star, Camera cam, Vector3d camWorld, Vec3d rel, double distance, Vec3d right, Vec3d up, float day)
        {
            CelestialBody s = star.Found;
            GlowStyle g = star.Glow;
            Rgba colour = new Rgba(star.Colour.r, star.Colour.g, star.Colour.b, 1f);
            double flash = star.Look == "pulsar" ? 0.35 + 0.65 * SkyMath.Pulse(Time.realtimeSinceStartup) : 1;
            float corona = CoronaStrength(star, distance, day);
            if (corona > 0.01f)
            {
                // too far for the camera to draw the ball itself: give the corona a face, or it is a hollow ring
                bool hasFace = settings.Surfaces && g.Surface != SkySurface.None && !drawnByStellarEffects.Contains(star.Body);
                if (!hasFace && SkyMath.NeedsStandIn(distance, s.Radius, cam.farClipPlane))
                {
                    Rgba face = Rgba.Lerp(colour, new Rgba(1f, 1f, 1f, 1f), 0.4f);
                    face.a = Mathf.Clamp01(corona);
                    SkyCorona.Disk(coronaLoops, rel, right, up, s.Radius, face);
                }
                Vec3d pole = V(Pole(g));
                // one whose ball is not ours to draw (the magnetar) has its light from the shader all the same
                if (settings.Surfaces && !hasFace && settings.StarShaders && starShaders.Ready
                    && StarImpostor.Fill(starNumbers, rel, V(Planetarium.Rotation * new Vector3d(0, 1, 0)), pole, s.Radius, g, colour,
                                         Time.realtimeSinceStartup, 0f, Mathf.Clamp01(corona)))
                    star.Shaded = starShaders.Draw(starNumbers, proxyRadius, eyeAt, eyeLayer);
                SkyCorona.Draw(coronaRays, coronaWisps, coronaLoops, rel, right, up, pole, s.Radius, g, colour, Time.realtimeSinceStartup, corona,
                               !star.Shaded);
                if (!star.Said)
                {
                    star.Said = true;
                    Debug.Log("[PhoenixSky] corona on " + star.Body + " (" + star.Kind + ")");
                }
            }

            // the sun of the sky you stand under still flares by day
            double strength = settings.FlareLight * flash * SkyFlare.Strength(star.Luminosity, distance, s.Radius)
                              * (s == skyLight ? Math.Max(day, 0.8f) : day);
            // what stands in the way is worked out later, and only for those that could be among the few drawn
            if (strength > 0.02) flares.Add(new PendingFlare { At = rel, Body = s, Strength = strength, Style = g, Colour = colour, Radius = s.Radius });
        }

        void DrawFlares(Camera cam, Vector3d camWorld)
        {
            if (flares.Count == 0) return;
            flares.Sort((a, b) => b.Strength.CompareTo(a.Strength));
            unhidden.Clear();
            foreach (PendingFlare f in flares) unhidden.Add(f.Strength);
            int drawn = SkyFlare.Brightest(unhidden, i => Visible(cam, camWorld, flares[i].Body, flares[i].At, flares[i].Radius), 0.02,
                                           brightest, strengths);
            FlareView view = View(cam);
            for (int i = 0; i < drawn; i++)
            {
                PendingFlare f = flares[brightest[i]];
                SkyFlare.Draw(flat, view, f.At, f.Style, f.Colour, Time.realtimeSinceStartup, (float)strengths[i], FlareDepth(cam), f.Radius, strengths[i] / f.Strength);
            }
        }

        // A black hole's corona over and under its disk, and what its glare does in the lens. "late": its disk is
        // painted over the finished picture, so whatever is on the camera's side of it has to be drawn after that.
        void HoleGlows(Camera cam, Vector3d camWorld, CelestialBody hole, Vec3d at, Vec3d axis, double rs, GlowStyle g, Rgba colour,
                       double flare, bool late, float day)
        {
            double distance = at.Length;
            Vec3d toward = at.Normalized;
            // looked at straight down its axis the near corona would lie over the shadow: it fades out there
            double aside = SkyShapes.Smooth(0.2, 0.6, Vec3d.Cross(toward, axis).Length);
            double size = SkyCorona.LampRadii * rs, height = SkyCorona.LampHeightRadii * rs;
            // once the hole is big on screen the lamps and their flare would stand off it like a star of their own
            double seen = SkyShapes.Smooth(0.0030, 0.0075, rs / distance);
            float light = (float)(settings.CoronaLight * day * aside * SkyShapes.Smooth(0.002, 0.01, 4 * size / distance) * (1 - 0.75 * seen));
            Vec3d nearSide = Vec3d.Dot(axis, toward) < 0 ? axis : axis * -1;
            for (int end = -1; end <= 1; end += 2)
            {
                Vec3d centre = at + nearSide * (end * height), right, up;
                SkyShapes.Facing(centre, axis, out right, out up);
                bool over = late && end > 0;
                SkyCorona.Lamp(over ? nearRays : coronaRays, over ? nearWisps : coronaWisps, over ? nearGlow : coronaLoops,
                               centre, right, up, size, g, colour, Time.realtimeSinceStartup, light);
            }

            // the flare comes from the near corona
            Vec3d from = at + axis * (SkyCorona.LampSide(Vec3d.Dot(axis, toward)) * height);
            double strength = flare * aside * (1 - seen);
            if (late)
                shapes.PhotonRing(nearRing, at, axis, rs, 2 * Math.Tan(cam.fieldOfView * Math.PI / 360) / Math.Max(1, cam.pixelHeight),
                                  (float)(settings.CoronaLight * day * SkyShapes.Smooth(0.0012, 0.003, rs / distance)));
            if (!(strength > 0.02)) return;
            strength *= Visible(cam, camWorld, hole, from, 4 * rs);
            if (strength > 0.02)
                SkyFlare.Draw(flat, View(cam), from, g, colour, Time.realtimeSinceStartup, (float)strength, FlareDepth(cam));
        }

        // the small black hole of the nucleus: the same, to its own size and tilt
        void SmallHoleGlows(StarLook star, Camera cam, Vector3d camWorld, Vec3d rel, double distance, float day)
        {
            CelestialBody s = star.Found;
            SmallJet drawnByOther = smallJets.Find(j => j.Body == star.Body);
            Vector3d normal = drawnByOther != null ? drawnByOther.Normal : new Vector3d(0.3, 0.9, 0.2).normalized;
            Vector3d turned = (Planetarium.Rotation * normal).normalized;
            bool late = drawnByOther != null && distance < 3000 * s.Radius && !InAir(camWorld);
            double flare = settings.FlareLight * day * SkyFlare.Strength(star.Luminosity, distance, s.Radius);
            HoleGlows(cam, camWorld, s, rel, V(turned), s.Radius, star.Glow, new Rgba(star.Colour.r, star.Colour.g, star.Colour.b, 1f),
                      flare, late, day);
        }

        // The unnamed stars. Their places never change, so the mesh is built again only once the camera has moved far
        // enough to shift them; in between it is just turned with KSP's rotating frame.
        // eye: the camera from the black hole, in metres.
        void Field(Vector3 scaledCamera, Vec3d eye, Vec3d axis, Vec3d side, Vec3d depth, double radius, float light, int unityLayer)
        {
            if (!(light > 0.01f))
            {
                fieldLayer.Hide();
                return;
            }
            Vec3d local = new Vec3d(Vec3d.Dot(eye, side), Vec3d.Dot(eye, axis), Vec3d.Dot(eye, depth));
            if (!fieldLayer.Built || (local - fieldEye).Length > 1e12 || Math.Abs(light - fieldLight) > 0.01f || radius != fieldRadius)
            {
                fieldEye = local;
                fieldLight = light;
                fieldRadius = radius;
                fieldLayer.Begin(radius);
                field.Draw(fieldLayer, local, SkyShapes.ShadowRadii * settings.HorizonRadius, light);
                fieldLayer.End(scaledCamera, unityLayer);
            }
            Quaternion turn = Quaternion.LookRotation(new Vector3((float)depth.x, (float)depth.y, (float)depth.z),
                                                      new Vector3((float)axis.x, (float)axis.y, (float)axis.z));
            fieldLayer.Show(scaledCamera, turn, unityLayer);
        }

        // the world whose air the camera may be looking out through, if any
        static CelestialBody AirBody()
        {
            if (MapView.MapIsEnabled) return null;
            CelestialBody air = null;
            if (HighLogic.LoadedScene == GameScenes.FLIGHT) air = FlightGlobals.currentMainBody;
            else if (HighLogic.LoadedScene == GameScenes.SPACECENTER) air = FlightGlobals.GetHomeBody();
            return air != null && air.atmosphere ? air : null;
        }

        static bool InAir(Vector3d camWorld)
        {
            CelestialBody air = AirBody();
            return air != null && (camWorld - air.position).magnitude - air.Radius < air.atmosphereDepth;
        }

        // The sky washes out only for a camera inside lit air.
        double Daylight(Vector3d camWorld, bool inSystem)
        {
            CelestialBody air = AirBody();
            if (air == null) return 1;
            Vector3d up = camWorld - air.position;
            double altitude = up.magnitude - air.Radius;
            CelestialBody light = LightSourceOf(air, inSystem);
            double elevation = Vector3d.Dot((light.position - camWorld).normalized, up.normalized);
            return SkyMath.DayFade(altitude, air.atmosphereDepth, elevation);
        }

        // The star whose light a world's sky answers to: the nearest star up its chain of parents (a planet of one of
        // the nucleus stars has that star; Ignavar's moons have the black hole; Kerbin has Kerbol).
        CelestialBody LightSourceOf(CelestialBody air, bool inSystem)
        {
            CelestialBody c = air.referenceBody;
            while (c != null && c != body && !c.isStar && !settings.Stars.Exists(s => s.Body == c.bodyName)) c = c.referenceBody;
            if (c != null) return c;
            return inSystem ? body : Planetarium.fetch.Sun;
        }

        // The nucleus stars. Their real disks are far too small to see, so each gets
        // a glint sized by how bright it appears, and its own corona and lens flare once it is near enough.
        void Stars(Camera cam, Vector3d camWorld, Vec3d axis, float outside, float day)
        {
            float farClip = cam.farClipPlane;
            foreach (StarLook star in settings.Stars)
            {
                star.Faced = false;
                if (star.Found == null)
                {
                    if (Time.realtimeSinceStartup < star.NextSearch) continue;
                    star.NextSearch = Time.realtimeSinceStartup + 5f;
                    star.Found = FlightGlobals.Bodies.Find(b => b.bodyName == star.Body);
                    if (star.Found == null) continue;
                }
                CelestialBody s = star.Found;
                Vec3d rel = Seen(s, cam, camWorld);
                double distance = rel.Length;
                if (double.IsNaN(distance) || !(distance > s.Radius * 1.05)) continue;
                if (debugMode != 8)
                {
                    Wind(star, rel, distance, day);
                    Bow(star, rel, distance, day);
                }

                // in the nucleus a star is as big as its brightness says; from outside (Kerbin) every one is made
                // large enough to see, at the angle it truly has from the camera, so the cluster shows round the core
                double angle, shows;
                SkyMath.StarGlint(star.Luminosity, distance, s.Radius, farClip, out angle, out shows);
                angle = Math.Max(angle, SkyMath.StarSize(star.Luminosity, distance, outside));
                float k = settings.StarLight * day;
                float fade = (float)shows * k;
                if (star.Look == "pulsar") fade *= (float)SkyMath.Pulse(Time.realtimeSinceStartup);

                Vec3d right, up;
                SkyShapes.Facing(rel, out right, out up);
                double size = angle * distance;
                Color c = star.Colour;
                // where the face can be seen, the soft glint gives way to it
                float face = Face(star, cam, rel, distance, day);
                Pair(star, cam, camWorld, rel, day);
                fade *= 1f - 0.8f * face * (float)SkyShapes.Smooth(0.002, 0.006, s.Radius / distance);
                if (fade > 0.01f)
                {
                    Rgba tint = new Rgba(c.r, c.g, c.b, 1f);
                    bool hole = star.Look == "hole";
                    double spike = hole ? 0 : SkyMath.SpikeLength(star.Luminosity, angle);
                    // a star that flares in the lens has its starburst there: the fixed spikes make way for it
                    if (debugMode != 7)
                        spike *= 1 - SkyShapes.Smooth(0.05, 0.35, settings.FlareLight * SkyFlare.Strength(star.Luminosity, distance, s.Radius));
                    SkyShapes.StarSprite(layers, rel, right, up, angle, spike, tint, hole ? fade * 0.6f : fade);
                    if (!hole)
                    {
                        Rgba hot = Rgba.Lerp(tint, new Rgba(1f, 1f, 1f, 1f), 0.7f);
                        hot.a = Mathf.Clamp01(fade);
                        SkyShapes.Billboard(layers.Glints, rel, right * (size * 0.32), up * (size * 0.32), hot);
                    }
                }
                if (debugMode != 7)
                {
                    if (star.Look == "hole") SmallHoleGlows(star, cam, camWorld, rel, distance, day);
                    else Glows(star, cam, camWorld, rel, distance, right, up, day);
                    Magnetar(star, rel, distance, day);
                }
                // gas clouds are only drawn from inside the nucleus: they thin away on the way out
                float inside = 1f - (float)SkyShapes.Smooth(0.2, 0.5, outside);
                if (!(inside > 0f)) continue;
                if (star.Look == "wind")
                {
                    // gas blown off by the star
                    double wind = Math.Max(3.5 * size, 14 * s.Radius);
                    Color w = star.Colour;
                    w.a = Mathf.Clamp01(0.16f * k * inside);
                    clouds.Billboard(rel, right * wind, up * wind, w);
                }
                else if (star.Look == "cloud")
                {
                    DustCloud(star, s, rel, distance, size, k * inside);
                }
            }
        }

        // The dust-wrapped object is drawn out along its path as it dives past the black hole.
        void DustCloud(StarLook star, CelestialBody s, Vec3d rel, double distance, double size, float k)
        {
            if (s.orbit == null || body == null) return;
            double now = Planetarium.GetUniversalTime();
            Vector3d motion = s.orbit.getPositionAtUT(now + 100000) - s.orbit.getPositionAtUT(now);
            Vec3d along = V(motion);
            Vec3d view = rel.Normalized;
            // the part of the motion that is visible from here
            Vec3d flat = along - view * Vec3d.Dot(along, view);
            double aside = along.Length > 0 ? Math.Min(1, flat.Length / along.Length) : 1;
            if (!(flat.Length > 0) || flat.IsBad) flat = SkyMath.RibbonSide(rel, new Vec3d(0, 1, 0));
            flat = flat.Normalized;
            Vec3d across = Vec3d.Cross(view, flat).Normalized;
            double stretch = SkyMath.CloudStretch((s.position - body.position).magnitude,
                                                  s.orbit.semiMajorAxis * (1 - s.orbit.eccentricity),
                                                  s.orbit.semiMajorAxis * (1 + s.orbit.eccentricity));
            double wide = Math.Max(3 * size, 20 * s.Radius), thin = wide / Math.Sqrt(stretch);
            Color c = star.Colour;
            c.a = Mathf.Clamp01(0.45f * k);
            // coming straight at the camera it is as round as it is wide
            clouds.Billboard(rel, flat * SkyShapes.Foreshortened(wide * stretch, thin, aside), across * thin, c);
        }

        // Keep Singularity's disk square to the jets (KSP rotates its world frame), and hide it while standing in.
        void SyncLens(Vec3d axis, bool hide)
        {
            try
            {
                if (lens == null)
                {
                    if (body == null || body.scaledBody == null || Time.realtimeSinceStartup < nextLensSearch) return;
                    // a full search walks every component under the scaled body: quick at first, then rarely
                    nextLensSearch = Time.realtimeSinceStartup + (lensSearches < 5 ? 2f : 30f);
                    foreach (MonoBehaviour c in body.scaledBody.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (c == null || c.GetType().Name != "SingularityObject") continue;
                        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                        lens = c;
                        lensSearches = 0;          // the next scene makes a new one, to be looked for just as keenly
                        lensMaterial = c.GetType().GetField("singularityMaterial", Any);
                        lensCopyMaterial = c.GetType().GetField("stackedCopyMaterial", Any);
                        lensRenderer = c.GetType().GetField("singularityMeshRenderer", Any);
                        Debug.Log("[PhoenixSky] found Singularity object on " + body.bodyName);
                        break;
                    }
                    if (lens == null)
                    {
                        if (++lensSearches == 5) Debug.LogWarning("[PhoenixSky] no Singularity object found on " + body.bodyName);
                        return;
                    }
                }
                if (axis.Length > 0.5)
                {
                    Vector3 n = new Vector3((float)axis.x, (float)axis.y, (float)axis.z);
                    SetNormal(lensMaterial, n);
                    SetNormal(lensCopyMaterial, n);
                }
                if (lensRenderer != null)
                {
                    MeshRenderer r = lensRenderer.GetValue(lens) as MeshRenderer;
                    if (r != null && hide && r.enabled) { r.enabled = false; lensHiddenByUs = true; }
                    else if (r != null && !hide && lensHiddenByUs) { r.enabled = true; lensHiddenByUs = false; }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PhoenixSky] could not adjust Singularity: " + e.Message);
                lens = null;
                nextLensSearch = float.MaxValue;
            }
        }

        void SetNormal(FieldInfo field, Vector3 normal)
        {
            if (field == null) return;
            Material m = field.GetValue(lens) as Material;
            if (m != null) m.SetVector("diskNormal", normal);
        }
    }
}
