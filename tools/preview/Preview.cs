using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using PhoenixSky;

// Draws the sky shapes to a picture from camera positions around the black hole, without starting the game.
// It uses the same texture shapes (SkyTextures) and the pack's accretion-disk strip, so it shows the real look
// up to the game's blending and lens effects.
//   Preview.exe out.png dist,azimuth,elevation [dist,azimuth,elevation ...]
// dist in metres from the black hole; azimuth/elevation in degrees, measured from the sight line,
// elevation towards the jet axis. The camera always looks at the black hole, "up" is the jet axis.
//   SKY_LAYERS=name,name  limits the drawing;  SKY_FOV=30  sets the field of view;  SKY_STARS=1  adds demo stars
//   SKY_SIZE=3  draws each picture three times larger, close to what a 1080p screen shows
//   Preview.exe out.png kind:body:seconds:radiiAway[:flare] ...  draws one star's corona and lens flare
public static class Preview
{
    static readonly int Size = int.Parse(Environment.GetEnvironmentVariable("SKY_SIZE") ?? "1");
    static readonly int W = 480 * Size, H = 270 * Size;
    static readonly double FovDegrees = double.Parse(Environment.GetEnvironmentVariable("SKY_FOV") ?? "60");

    class Layer
    {
        public string Name;
        public RecordingMesh Mesh;
        public Func<float, float, float> Alpha;     // null: plain
        public bool Disk, Black, Wrap, Solid;
        public bool Over;                            // laid over what is there, by its own alpha
        public Func<double, double, float> Shade;    // grey picture the colour is multiplied by
    }

    // the grey map of a star's grain, read the way the game reads a PNG: v 0 is its bottom row
    static Func<double, double, float> Face(string name)
    {
        string root = Environment.GetEnvironmentVariable("PHOENIX_ROOT") ?? "";
        string path = Path.Combine(root, "GameData", "PhoenixA", "Textures", "PluginData", "Stars", name + ".png");
        Bitmap bmp = new Bitmap(path);
        int w = bmp.Width, h = bmp.Height;
        float[] grey = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) grey[y * w + x] = bmp.GetPixel(x, y).R / 255f;
        bmp.Dispose();
        return delegate(double u, double v)
        {
            u -= Math.Floor(u);
            v = Math.Max(0, Math.Min(1, v));
            return grey[Math.Min(h - 1, (int)((1 - v) * h)) * w + Math.Min(w - 1, (int)(u * w))];
        };
    }

    static byte[] diskPixels;
    static int diskW, diskH;

    static void LoadDisk()
    {
        string root = Environment.GetEnvironmentVariable("PHOENIX_ROOT") ?? "";
        string path = Path.Combine(root, "GameData", "PhoenixA", "Textures", "PluginData", "AccretionDisk.png");
        if (!File.Exists(path)) return;
        using (Bitmap bmp = new Bitmap(path))
        {
            diskW = bmp.Width; diskH = bmp.Height;
            diskPixels = new byte[diskW * diskH * 4];
            for (int y = 0; y < diskH; y++)
                for (int x = 0; x < diskW; x++)
                {
                    Color c = bmp.GetPixel(x, y);
                    int o = (y * diskW + x) * 4;
                    diskPixels[o] = c.R; diskPixels[o + 1] = c.G; diskPixels[o + 2] = c.B; diskPixels[o + 3] = c.A;
                }
        }
    }

    public static int Main(string[] args)
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        if (args.Length < 2) { Console.WriteLine("usage: Preview out.png dist,az,el ..."); return 2; }
        LoadDisk();
        List<double[]> poses = new List<double[]>();
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i].Contains(":")) { poses.Add(null); continue; }
            string[] p = args[i].Split(',');
            poses.Add(new[] { double.Parse(p[0]), double.Parse(p[1]), double.Parse(p[2]) });
        }
        int columns = Math.Min(3, poses.Count), rows = (poses.Count + columns - 1) / columns;
        using (Bitmap sheet = new Bitmap(columns * W, rows * H))
        using (Graphics g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.Black);
            for (int i = 0; i < poses.Count; i++)
            {
                using (Bitmap one = poses[i] == null ? Glow(args[i + 1]) : Render(poses[i][0], poses[i][1], poses[i][2]))
                    g.DrawImageUnscaled(one, (i % columns) * W, (i / columns) * H);
                g.DrawString(poses[i] == null ? args[i + 1] : string.Format("{0:G3} m  az {1}  el {2}", poses[i][0], poses[i][1], poses[i][2]),
                             SystemFonts.DefaultFont, Brushes.Yellow, (i % columns) * W + 4, (i / columns) * H + 2);
            }
            sheet.Save(args[0], ImageFormat.Png);
        }
        Console.WriteLine("wrote " + args[0]);
        return 0;
    }

    // a few nucleus stars at fixed spots, to see the sprites: luminosity, offset (horizon radii), colour
    static readonly double[][] DemoStars =
    {
        new[] { 1e6, 900, 400, -300, 0.7, 0.8, 1.0 }, new[] { 4e4, -1200, 200, 500, 0.7, 0.85, 1.0 },
        new[] { 5000, 1500, -700, 900, 1.0, 0.8, 0.5 }, new[] { 300, -500, -400, -800, 1.0, 0.6, 0.3 },
        new[] { 8000, 2500, 1500, -1800, 1.0, 0.55, 0.3 }, new[] { 20, 200, 800, 1700, 0.9, 0.9, 1.0 }
    };

    static Bitmap Render(double dist, double azimuth, double elevation)
    {
        const double Rs = 2.954e13;
        Vec3d sight = new Vec3d(0.72776, -0.67816, 0.10228).Normalized;
        Vec3d axis = SkyMath.JetAxis(sight, new Vec3d(0, 1, 0));
        Vec3d side = Vec3d.Cross(axis, sight).Normalized;

        double az = azimuth * Math.PI / 180, el = elevation * Math.PI / 180;
        Vec3d dir = (side * Math.Cos(az) + sight * Math.Sin(az)) * Math.Cos(el) + axis * Math.Sin(el);
        Vec3d camera = dir * dist;                   // black hole at the origin
        Vec3d forward = (camera * -1).Normalized;

        SkyLook look = new SkyLook();
        look.NearHandover = double.Parse(Environment.GetEnvironmentVariable("SKY_HANDOVER") ?? "0", System.Globalization.CultureInfo.InvariantCulture);   // as with StellarEffects
        // SKY_SMALL=5900 draws the jets of a small black hole of that radius instead (use SKY_LAYERS=jetglow,jetcore,hotspots)
        double small = double.Parse(Environment.GetEnvironmentVariable("SKY_SMALL") ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        if (small > 0)
            look = new SkyLook { HorizonRadius = small, NorthJet = 450 * small, SouthJet = 450 * small, Collimation = 1e4 * small,
                                 Lobes = false, ThinAngle = 0.35 };
        SkyShapes shapes = new SkyShapes(look);
        RecordingMesh[] m = new RecordingMesh[17];
        for (int i = 0; i < m.Length; i++) m[i] = new RecordingMesh();
        SkyLayers layers = new SkyLayers
        {
            Halo = m[0], Filaments = m[1], Lobes = m[2], HotSpots = m[3], DiskFar = m[4], Arc = m[5],
            Shadow = m[6], Ring = m[7], DiskNear = m[8], JetGlow = m[9], JetCore = m[10], Core = m[11],
            Spikes = m[12], Glints = m[13], GalaxyArt = m[14], Sparks = m[15]
        };

        const double Soi = 3e17;
        float outside = (float)Math.Max(0, Math.Min(1, (dist - Soi) / (2 * Soi)));
        double drawn = SkyMath.EffectiveDistance(dist, Soi, 3e20);
        Vec3d toward = forward;
        Vec3d holeDrawn = toward * drawn;
        if (outside > 0f) shapes.Galaxy(layers, holeDrawn, outside);
        shapes.Nucleus(layers, holeDrawn, axis, 1 - outside);
        if (outside < 1f)
        {
            // the crowd of stars is built in the cluster's own frame: turn it into the preview's
            RecordingMesh field = new RecordingMesh();
            new StarField(Rs, 4111).Draw(field, new Vec3d(Vec3d.Dot(camera, side), Vec3d.Dot(camera, axis), Vec3d.Dot(camera, sight)),
                                         2.598 * Rs, 1 - outside);
            for (int i = 0; i < field.Positions.Count; i++)
            {
                Vec3d p = field.Positions[i];
                m[16].Add(side * p.x + axis * p.y + sight * p.z, field.Us[i], field.Vs[i], field.Colours[i]);
            }
            foreach (int[] q in field.Quads) m[16].Quad(q[0], q[1], q[2], q[3]);
        }
        shapes.Filaments(layers, holeDrawn, axis, side, sight, 1f);
        shapes.Jets(layers, holeDrawn, toward, axis, side, 4.0, 1f);
        if (outside > 0f) shapes.Core(layers, holeDrawn, drawn, outside);
        if (outside < 1f) shapes.StandIn(layers, holeDrawn, toward, axis, side, 4.0, 1f);
        if (Environment.GetEnvironmentVariable("SKY_STARS") == "1")
        {
            foreach (double[] s in DemoStars)
            {
                // true positions as seen from the camera, as the game draws them
                Vec3d offset = new Vec3d(s[1], s[2], s[3]) * Rs;
                Vec3d rel = camera * -1 + offset;
                double d = rel.Length;
                double size = SkyMath.StarSize(s[0], d, outside), spike = SkyMath.SpikeLength(s[0], size);
                Vec3d right, up;
                SkyShapes.Facing(rel, out right, out up);
                SkyShapes.StarSprite(layers, rel, right, up, size, spike, new Rgba((float)s[4], (float)s[5], (float)s[6], 1f), 1f);
            }
        }

        // SKY_LAMPS=1: a black hole's coronae over and under its disk, as the game places them
        RecordingMesh lampRays = new RecordingMesh(), lampWisps = new RecordingMesh(), lampGlow = new RecordingMesh();
        if (Environment.GetEnvironmentVariable("SKY_LAMPS") == "1" && outside < 1f)
            for (int end = -1; end <= 1; end += 2)
            {
                Vec3d centre = camera * -1 + axis * (end * SkyCorona.LampHeightRadii * Rs), a, b;
                SkyShapes.Facing(centre, axis, out a, out b);
                SkyCorona.Lamp(lampRays, lampWisps, lampGlow, centre, a, b, SkyCorona.LampRadii * Rs, GlowStyles.For("hole", "PhoenixA"),
                               new Rgba(0.68f, 0.68f, 1f, 1f), 4.0, 1f);
            }
        Layer[] order =
        {
            L("halo", m[0], SkyTextures.Glow), L("galaxyart", m[14], SkyTextures.Galaxy), L("sparks", m[15], SkyTextures.Point), L("field", m[16], SkyTextures.Point), L("filaments", m[1], SkyTextures.Lobe), L("lobes", m[2], SkyTextures.JetLobe),
            L("hotspots", m[3], SkyTextures.Glow), D("diskfar", m[4]), D("arc", m[5]),
            B("shadow", m[6]), L("ring", m[7], null), D("disknear", m[8]),
            L("jetglow", m[9], SkyTextures.Sheath), L("jetcore", m[10], SkyTextures.Beam), L("core", m[11], SkyTextures.Glow),
            L("spikes", m[12], SkyTextures.Star), L("glints", m[13], SkyTextures.Glow),
            W2("lamprays", lampRays, SkyTextures.Rays), W2("lampwisps", lampWisps, SkyTextures.Wisp), L("lampglow", lampGlow, SkyTextures.Glow)
        };

        Vec3d rightV = Vec3d.Cross(axis, forward).Normalized;
        if (rightV.Length < 0.5) rightV = Vec3d.Cross(new Vec3d(1, 0, 0), forward).Normalized;
        Vec3d upV = Vec3d.Cross(forward, rightV).Normalized;
        double focal = (H / 2.0) / Math.Tan(FovDegrees * Math.PI / 360);

        float[] buf = new float[W * H * 3];
        string only = Environment.GetEnvironmentVariable("SKY_LAYERS");
        foreach (Layer layer in order)
            if (string.IsNullOrEmpty(only) || ("," + only + ",").Contains("," + layer.Name + ",")) Draw(layer, buf, forward, rightV, upV, focal);

        Bitmap bmp = new Bitmap(W, H);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int k = (y * W + x) * 3;
                int r = (int)(255 * Math.Min(1f, buf[k])), gg = (int)(255 * Math.Min(1f, buf[k + 1])), b = (int)(255 * Math.Min(1f, buf[k + 2]));
                bmp.SetPixel(x, y, Color.FromArgb(r, gg, b));
            }
        return bmp;
    }

    static Layer W2(string name, RecordingMesh m, Func<float, float, float> alpha) { return new Layer { Name = name, Mesh = m, Alpha = alpha, Wrap = true }; }

    // one star close up: corona, disk, flare. The camera sits at the origin and looks along z.
    static Bitmap Glow(string pose)
    {
        string[] p = pose.Split(':');
        if (p[0] == "gate") return Gate(p[1], double.Parse(p[2]), double.Parse(p[3]));
        if (p[0] == "pair") return Pair(p[1], double.Parse(p[2]), double.Parse(p[3]));
        if (p[0] == "bow") return Bow(p[1], p[2], double.Parse(p[3]), double.Parse(p[4]), double.Parse(p[5]), p.Length > 6 ? double.Parse(p[6]) : 8.5);
        if (p[0] == "meteors") return Meteors(double.Parse(p[1]), int.Parse(p[2]));
        if (p[0] == "transit") return Transit(p[1], double.Parse(p[2]));
        string kind = p[0], name = p[1];
        double seconds = double.Parse(p[2]), away = double.Parse(p[3]);
        float flare = p.Length > 4 ? float.Parse(p[4]) : 0.9f;
        const double Radius = 1e9;
        Rgba tint = kind == "hot" ? new Rgba(0.62f, 0.74f, 1f, 1f) : kind == "blue" ? new Rgba(0.74f, 0.84f, 1f, 1f)
                  : kind == "wolf" ? new Rgba(0.72f, 0.64f, 1f, 1f) : kind == "variable" ? new Rgba(0.86f, 0.90f, 1f, 1f)
                  : kind == "orange" ? new Rgba(1f, 0.72f, 0.40f, 1f) : kind == "red" || kind == "supergiant" ? new Rgba(1f, 0.50f, 0.24f, 1f)
                  : kind == "dust" ? new Rgba(1f, 0.42f, 0.26f, 1f) : kind == "magnetar" ? new Rgba(0.80f, 0.84f, 1f, 1f)
                  : kind == "hole" ? new Rgba(0.70f, 0.45f, 1f, 1f) : kind == "yellow" ? new Rgba(1f, 0.90f, 0.70f, 1f)
                  : kind == "ember" ? new Rgba(1f, 0.56f, 0.30f, 1f) : kind == "carbon" ? new Rgba(1f, 0.34f, 0.14f, 1f)
                  : new Rgba(0.92f, 0.95f, 1f, 1f);
        GlowStyle style = GlowStyles.For(kind, name);
        Vec3d forward = new Vec3d(0, 0, 1), rightV = new Vec3d(1, 0, 0), upV = new Vec3d(0, 1, 0);
        double focal = (H / 2.0) / Math.Tan(FovDegrees * Math.PI / 360), tan = Math.Tan(FovDegrees * Math.PI / 360);
        Vec3d direction = new Vec3d(-0.4513 * tan, 0.2817 * tan, 1).Normalized, rel = direction * (away * Radius);
        Vec3d right, up;
        SkyShapes.Facing(rel, upV, out right, out up);
        Vec3d pole = new Vec3d(0.25, 1, -0.3).Normalized;
        RecordingMesh[] m = new RecordingMesh[10];
        for (int i = 0; i < m.Length; i++) m[i] = new RecordingMesh();
        RecordingMesh windMesh = new RecordingMesh(), burstMesh = new RecordingMesh(), gasMesh = new RecordingMesh();
        if (kind == "hole") SkyCorona.Lamp(m[0], m[1], m[2], rel, right, up, Radius, style, tint, seconds, 1f);
        else SkyCorona.Draw(m[0], m[1], windMesh, rel, right, up, pole, Radius, style, tint, seconds, 1f);
        if (Environment.GetEnvironmentVariable("SKY_WIND") != "0")
            SkyWind.Draw(windMesh, burstMesh, rel, pole, new Vec3d(1, 0, 0), Radius, style, tint, seconds, 1f);
        // the star itself, over the inner part of its corona
        double rim = Radius * (kind == "hole" || style.Surface != SkySurface.None ? 0 : 1);
        RecordingMesh faceMesh = new RecordingMesh(), spotMesh = new RecordingMesh();
        SkySurface.Ball(faceMesh, rel, pole, Radius, style, tint, seconds, 1f);
        SkySurface.Spots(spotMesh, rel, pole, Radius, style, tint, seconds, 1f);
        if (kind != "hole")
            SkySurface.Glare(spotMesh, rel, pole, Radius, style, style.Surface != SkySurface.None, tint, seconds, 1f,
                             SkyFlare.Dazzle(SkyFlare.Size(Radius, rel.Length, tan), flare));
        Layer face = L("starface", faceMesh, null), spot = L("starspots", spotMesh, null);
        face.Over = spot.Over = true;
        if (style.Surface != SkySurface.None) face.Shade = Face(SkySurface.Textures[style.Surface]);
        // what plays over the face and round the edge (SKY_ACTIVITY=0 leaves it out)
        RecordingMesh boilMesh = new RecordingMesh(), rimMesh = new RecordingMesh(), loopMesh = new RecordingMesh();
        if (Environment.GetEnvironmentVariable("SKY_ACTIVITY") != "0" && kind != "hole")
        {
            SkyActivity.Boil(boilMesh, rel, pole, Radius, style, tint, seconds, 1f);
            SkyActivity.Halo(rimMesh, rel, Radius, style, tint, seconds, 1f);
            SkyActivity.Fringe(rimMesh, rel, Radius, style, tint, seconds, 1f);
            SkyActivity.Arches(loopMesh, rel, pole, Radius, style, tint, seconds, 1f);
            SkyActivity.Flares(loopMesh, rel, pole, Radius, style, tint, seconds, 1f);
            if (kind == "magnetar") SkyActivity.Magnet(gasMesh, loopMesh, rel, pole, new Vec3d(1, 0, 0), Radius, style, tint, seconds, 1f);
        }
        Layer boil = L("boil", boilMesh, null);
        boil.Shade = Face("Flecks");
        for (int i = 0; i < 96; i++)
        {
            double a = 2 * Math.PI * i / 96, b = 2 * Math.PI * (i + 1) / 96;
            int c = m[3].Add(rel, 0.5f, 0.5f, tint);
            int d = m[3].Add(rel + (right * Math.Cos(a) + up * Math.Sin(a)) * rim, 0.5f, 0.5f, tint);
            int e = m[3].Add(rel + (right * Math.Cos(b) + up * Math.Sin(b)) * rim, 0.5f, 0.5f, tint);
            m[3].Quad(c, d, e, e);
        }
        FlareLayers lens = new FlareLayers { Glow = m[4], Needle = m[5], Hex = m[6], Disc = m[7], Ring = m[8], Burst = m[9] };
        FlareView view = new FlareView { Forward = forward, Right = rightV, Up = upV, TanHalfHeight = tan, Aspect = (double)W / H };
        SkyFlare.Draw(lens, view, rel, style, tint, seconds, flare, 6e5, kind == "hole" ? 0 : Radius);
        Layer disk = L("stardisk", m[3], null);
        disk.Solid = true;
        Layer[] order =
        {
            disk, face, boil, spot, L("limb", rimMesh, null), L("arches", loopMesh, SkyTextures.Glow), W2("gas", gasMesh, SkyTextures.Fibre), L("wind", windMesh, SkyTextures.Glow), L("bursts", burstMesh, SkyTextures.Puff), W2("rays", m[0], SkyTextures.Rays), W2("wisps", m[1], SkyTextures.Wisp), L("lamp", m[2], SkyTextures.Glow),
            L("fglow", m[4], SkyTextures.Glow), L("fburst", m[9], SkyTextures.Burst), L("fneedle", m[5], SkyTextures.Needle), L("fhex", m[6], SkyTextures.Hex),
            L("fdisc", m[7], SkyTextures.Disc), L("fring", m[8], SkyTextures.RingGhost)
        };
        float[] buf = new float[W * H * 3];
        foreach (Layer layer in order) Draw(layer, buf, forward, rightV, upV, focal);
        return Picture(buf);
    }

    // pair:shock:seconds:separationsAway or pair:stream:...: two stars of a close pair and the gas between them
    static Bitmap Pair(string what, double seconds, double away)
    {
        bool stream = what == "stream";
        double sep = stream ? 2e9 : 4.5e9, one = stream ? 2.78e8 : 1.39e9, two = stream ? 3e7 : 1.25e9;
        Rgba tint = stream ? new Rgba(0.74f, 0.84f, 1f, 1f) : new Rgba(0.62f, 0.74f, 1f, 1f);
        Vec3d forward = new Vec3d(0, 0, 1), rightV = new Vec3d(1, 0, 0), upV = new Vec3d(0, 1, 0);
        double focal = (H / 2.0) / Math.Tan(FovDegrees * Math.PI / 360);
        Vec3d first = new Vec3d(-0.5 * sep, 0, away * sep), second = new Vec3d(0.5 * sep, 0, away * sep);
        GlowStyle a = GlowStyles.For(stream ? "blue" : "hot", "PHA_E1"), b = GlowStyles.For(stream ? "blue" : "hot", "PHA_E1b");
        RecordingMesh faces = new RecordingMesh(), rim = new RecordingMesh(), glows = new RecordingMesh(), sheet = new RecordingMesh(), gas = new RecordingMesh();
        Vec3d pole = new Vec3d(0.25, 1, -0.3).Normalized;
        // the donor on the right; for the stream the taker on the left is the small black hole
        SkySurface.Ball(faces, second, pole, stream ? one : two, b, tint, seconds, 1f);
        SkyActivity.Halo(rim, second, stream ? one : two, b, tint, seconds, 1f);
        if (!stream)
        {
            SkySurface.Ball(faces, first, pole, one, a, tint, seconds, 1f);
            SkyActivity.Halo(rim, first, one, a, tint, seconds, 1f);
            SkyActivity.Shock(sheet, glows, first, one, second, two, tint, seconds, 1f);
        }
        else SkyStream.Draw(gas, sheet, glows, second, first, one, new Vec3d(0, 0.9, -0.45), tint, seconds, 1f);
        Layer face = L("faces", faces, null);
        face.Over = true;
        face.Shade = Face(SkySurface.Textures[a.Surface]);
        float[] buf = new float[W * H * 3];
        Layer edge = L("limb", rim, null), streaks = stream ? W2("sheet", sheet, SkyTextures.Wisp) : L("sheet", sheet, SkyTextures.Shell), threads = W2("gas", gas, SkyTextures.Fibre), dots = L("glows", glows, SkyTextures.Glow);
        // a stream's disk and its falling gas hide what they are painted over, and the disk comes first
        dots.Over = threads.Over = stream;
        foreach (Layer layer in stream ? new[] { face, edge, dots, streaks, threads } : new[] { face, edge, streaks, threads, dots })
            Draw(layer, buf, forward, rightV, upV, focal);
        return Picture(buf);
    }

    // bow:kind:body:seconds:standoffsAway:heading[:towards]: a fast star's bow shock; heading 0 is to the right, 90 up; towards:
    // how many degrees it comes at the camera (90 straight at it, -90 straight away)
    static Bitmap Bow(string kind, string name, double seconds, double away, double heading, double towards)
    {
        const double Radius = 1e9;
        Rgba tint = kind == "hot" || kind == "blue" ? new Rgba(0.68f, 0.79f, 1f, 1f) : kind == "red" || kind == "dust" ? new Rgba(1f, 0.46f, 0.25f, 1f)
                  : new Rgba(0.92f, 0.95f, 1f, 1f);
        GlowStyle style = GlowStyles.For(kind, name);
        double standoff = 0.55 * style.WindReach * Radius;
        Vec3d forward = new Vec3d(0, 0, 1), rightV = new Vec3d(1, 0, 0), upV = new Vec3d(0, 1, 0);
        double focal = (H / 2.0) / Math.Tan(FovDegrees * Math.PI / 360);
        Vec3d rel = forward * (away * standoff), right, up;
        SkyShapes.Facing(rel, upV, out right, out up);
        double h = heading * Math.PI / 180, z = towards * Math.PI / 180;
        Vec3d way = new Vec3d(Math.Cos(h) * Math.Cos(z), Math.Sin(h) * Math.Cos(z), -Math.Sin(z));
        RecordingMesh rays = new RecordingMesh(), wisps = new RecordingMesh();
        RecordingMesh windMesh = new RecordingMesh(), burstMesh = new RecordingMesh(), gasMesh = new RecordingMesh();
        RecordingMesh sheet = new RecordingMesh(), faces = new RecordingMesh();
        Vec3d pole = new Vec3d(0.25, 1, -0.3).Normalized;
        SkyCorona.Draw(rays, wisps, windMesh, rel, right, up, pole, Radius, style, tint, seconds, 1f);
        SkyWind.Draw(windMesh, burstMesh, rel, pole, new Vec3d(1, 0, 0), Radius, style, tint, seconds, 1f);
        if (style.Surface != SkySurface.None) SkySurface.Ball(faces, rel, pole, Radius, style, tint, seconds, 1f);
        SkyActivity.Bow(gasMesh, sheet, rel, way, standoff, tint, seconds, 1f);
        Layer face = L("faces", faces, null);
        face.Over = true;
        if (style.Surface != SkySurface.None) face.Shade = Face(SkySurface.Textures[style.Surface]);
        float[] buf = new float[W * H * 3];
        Stars(buf, 500);
        foreach (Layer layer in new[] { face, W2("gas", gasMesh, SkyTextures.Fibre), L("wind", windMesh, SkyTextures.Glow), L("bursts", burstMesh, SkyTextures.Puff),
                                        W2("rays", rays, SkyTextures.Rays), W2("wisps", wisps, SkyTextures.Wisp),
                                        L("sheet", sheet, SkyTextures.Shell) })
            Draw(layer, buf, forward, rightV, upV, focal);
        return Picture(buf);
    }

    // meteors:seconds:count: the night sky of a world with air, looking 40 degrees up; "count" moments laid over
    // each other, as a long exposure
    static Bitmap Meteors(double seconds, int count)
    {
        Vec3d forward = new Vec3d(0, 0, 1), rightV = new Vec3d(1, 0, 0), upV = new Vec3d(0, 1, 0);
        double focal = (H / 2.0) / Math.Tan(FovDegrees * Math.PI / 360);
        double pitch = 40 * Math.PI / 180;
        Vec3d zenith = new Vec3d(0, Math.Cos(pitch), Math.Sin(pitch));
        float[] buf = new float[W * H * 3];
        Stars(buf, 900);
        int seed = GlowStyles.SeedOf("PHA_B1"), drawn = 0;
        double t = seconds, last = -10;
        while (drawn < count && t < seconds + 3000)
        {
            RecordingMesh mesh = new RecordingMesh();
            SkyMeteors.Draw(mesh, zenith, 120000, seed, t, 1f);
            bool seen = false;
            foreach (Vec3d p in mesh.Positions)
                if (p.z > 0 && Math.Abs(focal * p.x / p.z) < W / 2.0 && Math.Abs(focal * p.y / p.z) < H / 2.0) { seen = true; break; }
            if (seen && (count == 1 || t - last > 1.5))
            {
                Draw(L("meteors", mesh, SkyTextures.Glow), buf, forward, rightV, upV, focal);
                drawn++;
                last = t;
            }
            t += 0.37;
        }
        return Picture(buf);
    }

    // transit:colour:since: the moment of coming out of a wormhole
    static Bitmap Transit(string name, double since)
    {
        Rgba tint = name == "Kerbin" ? new Rgba(0.95f, 0.55f, 0.20f, 1f) : name == "Ignavar" ? new Rgba(0.35f, 0.70f, 0.95f, 1f)
                  : name == "Tour" ? new Rgba(0.85f, 0.40f, 0.90f, 1f) : new Rgba(0.45f, 0.65f, 1f, 1f);
        Vec3d forward = new Vec3d(0, 0, 1), rightV = new Vec3d(1, 0, 0), upV = new Vec3d(0, 1, 0);
        double tan = Math.Tan(FovDegrees * Math.PI / 360), focal = (H / 2.0) / tan;
        FlareView view = new FlareView { Forward = forward, Right = rightV, Up = upV, TanHalfHeight = tan, Aspect = (double)W / H };
        RecordingMesh streaks = new RecordingMesh(), glow = new RecordingMesh();
        SkyTransit.Draw(streaks, glow, view, tint, since, 1f, 1e7);
        float[] buf = new float[W * H * 3];
        Stars(buf, 900);
        foreach (Layer layer in new[] { L("streaks", streaks, SkyTextures.Glow), L("light", glow, SkyTextures.Glow) })
            Draw(layer, buf, forward, rightV, upV, focal);
        return Picture(buf);
    }

    // a plain star field behind a picture
    static void Stars(float[] buf, int count)
    {
        Random random = new Random(7);
        for (int i = 0; i < count * Size * Size; i++)
        {
            int o = (random.Next(H) * W + random.Next(W)) * 3;
            float b = (float)Math.Pow(random.NextDouble(), 3) * 0.8f;
            buf[o] = buf[o + 1] = buf[o + 2] = b;
        }
    }

    // gate:colour:seconds:radiiAway: a wormhole mouth, with a stand-in for the window Singularity draws
    static Bitmap Gate(string name, double seconds, double away)
    {
        const double Throat = 21213;
        Rgba tint = name == "Kerbin" ? new Rgba(0.95f, 0.55f, 0.20f, 1f) : name == "Ignavar" ? new Rgba(0.35f, 0.70f, 0.95f, 1f)
                  : name == "Tour" ? new Rgba(0.85f, 0.40f, 0.90f, 1f) : name == "Gold" ? new Rgba(1f, 0.85f, 0.40f, 1f)
                  : name == "Crimson" ? new Rgba(1f, 0.35f, 0.30f, 1f) : new Rgba(0.45f, 0.65f, 1f, 1f);
        Vec3d forward = new Vec3d(0, 0, 1), rightV = new Vec3d(1, 0, 0), upV = new Vec3d(0, 1, 0);
        double focal = (H / 2.0) / Math.Tan(FovDegrees * Math.PI / 360);
        Vec3d rel = forward * (away * Throat), right, up;
        SkyShapes.Facing(rel, upV, out right, out up);
        float[] buf = new float[W * H * 3];

        // the sky behind, and the far side seen through the window
        double window = focal * Math.Tan(Math.Asin(Math.Min(0.95, 1 / away)));
        Random random = new Random(7);
        for (int i = 0; i < 900 * Size * Size; i++)
        {
            int o = (random.Next(H) * W + random.Next(W)) * 3;
            float b = (float)Math.Pow(random.NextDouble(), 3) * 0.8f;
            buf[o] = buf[o + 1] = buf[o + 2] = b;
        }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double dx = (x - W / 2.0) / window, dy = (y - H / 2.0) / window, r = Math.Sqrt(dx * dx + dy * dy);
                if (r >= 1) continue;
                int o = (y * W + x) * 3;
                double cloud = SkyNoise.Fbm(dx * 2.2 / (1.15 - r * 0.6) + 5, dy * 2.2 / (1.15 - r * 0.6) + 9, 4);
                float star = SkyNoise.Hash(x / Size, y / Size) > 0.992 ? 0.8f : 0f;
                buf[o] = (float)(0.20 * cloud * cloud) + star;
                buf[o + 1] = (float)(0.10 * cloud) + star;
                buf[o + 2] = (float)(0.30 * cloud) + star;
            }

        RecordingMesh light = new RecordingMesh(), flow = new RecordingMesh(), motes = new RecordingMesh();
        RecordingMesh glint = new RecordingMesh(), spikes = new RecordingMesh();
        double angle = Math.Asin(Math.Min(1.0, 1 / away));
        float near = (float)SkyShapes.Smooth(0.0015, 0.006, angle), far = (float)SkyGate.BeaconShows(angle, rel.Length);
        if (near > 0.01f)
            SkyGate.Draw(new GateLayers { Light = light, Flow = flow, Motes = motes }, rel, right, up, Throat,
                         GlowStyles.SeedOf("PHA_Gate" + name), tint, seconds, near);
        if (far > 0.01f) SkyGate.Beacon(glint, spikes, rel, right, up, 3, tint, seconds, far);
        Layer[] order =
        {
            W2("arms", flow, SkyTextures.Wisp), L("light", light, null), L("motes", motes, SkyTextures.Glow),
            L("glint", glint, SkyTextures.Glow), L("spikes", spikes, SkyTextures.Star)
        };
        foreach (Layer layer in order) Draw(layer, buf, forward, rightV, upV, focal);
        return Picture(buf);
    }

    static Bitmap Picture(float[] buf)
    {
        Bitmap bmp = new Bitmap(W, H);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int k = (y * W + x) * 3;
                int r = (int)(255 * Math.Min(1f, buf[k])), gg = (int)(255 * Math.Min(1f, buf[k + 1])), b = (int)(255 * Math.Min(1f, buf[k + 2]));
                bmp.SetPixel(x, y, Color.FromArgb(r, gg, b));
            }
        return bmp;
    }

    static Layer L(string name, RecordingMesh m, Func<float, float, float> alpha) { return new Layer { Name = name, Mesh = m, Alpha = alpha }; }
    static Layer D(string name, RecordingMesh m) { return new Layer { Name = name, Mesh = m, Disk = true }; }
    static Layer B(string name, RecordingMesh m) { return new Layer { Name = name, Mesh = m, Black = true }; }

    // vertex in camera space, before projection
    struct Cam { public double X, Y, Z; public float R, G, B, A; public double U, V; }

    static void Draw(Layer layer, float[] buf, Vec3d f, Vec3d r, Vec3d u, double focal)
    {
        RecordingMesh m = layer.Mesh;
        foreach (int[] q in m.Quads)
        {
            Tri(layer, buf, f, r, u, focal, q[0], q[2], q[1]);
            Tri(layer, buf, f, r, u, focal, q[1], q[2], q[3]);
        }
    }

    static Cam ToCam(RecordingMesh m, int i, Vec3d f, Vec3d r, Vec3d u)
    {
        Vec3d p = m.Positions[i];
        Rgba c = m.Colours[i];
        Cam cam = new Cam();
        cam.X = Vec3d.Dot(p, r); cam.Y = Vec3d.Dot(p, u); cam.Z = Vec3d.Dot(p, f);
        cam.R = c.r; cam.G = c.g; cam.B = c.b; cam.A = c.a;
        cam.U = m.Us[i]; cam.V = m.Vs[i];
        return cam;
    }

    static Cam Mix(Cam a, Cam b, double t)
    {
        Cam c = new Cam();
        c.X = a.X + (b.X - a.X) * t; c.Y = a.Y + (b.Y - a.Y) * t; c.Z = a.Z + (b.Z - a.Z) * t;
        c.R = (float)(a.R + (b.R - a.R) * t); c.G = (float)(a.G + (b.G - a.G) * t);
        c.B = (float)(a.B + (b.B - a.B) * t); c.A = (float)(a.A + (b.A - a.A) * t);
        c.U = a.U + (b.U - a.U) * t; c.V = a.V + (b.V - a.V) * t;
        return c;
    }

    static void Tri(Layer layer, float[] buf, Vec3d f, Vec3d r, Vec3d u, double focal, int ia, int ib, int ic)
    {
        List<Cam> poly = new List<Cam>(5);
        int[] ids = { ia, ib, ic };
        for (int k = 0; k < 3; k++) poly.Add(ToCam(layer.Mesh, ids[k], f, r, u));
        double Near = layer.Mesh.Positions.Count > 0 && layer.Mesh.Positions[0].Length < 1e12 ? 1e3 : 1e9;    // near things are looked at closely
        List<Cam> clipped = new List<Cam>();
        for (int i = 0; i < poly.Count; i++)
        {
            Cam a = poly[i], b = poly[(i + 1) % poly.Count];
            bool ain = a.Z > Near, bin = b.Z > Near;
            if (ain) clipped.Add(a);
            if (ain != bin) clipped.Add(Mix(a, b, (Near - a.Z) / (b.Z - a.Z)));
        }
        if (clipped.Count < 3) return;
        for (int i = 1; i + 1 < clipped.Count; i++) Fill(layer, buf, focal, clipped[0], clipped[i], clipped[i + 1]);
    }

    // texel of the disk strip: u wraps, v 0 = hot inner edge = bottom row
    static void DiskTexel(double u, double v, out float r, out float g, out float b, out float a)
    {
        if (diskPixels == null) { r = g = b = 1; a = 1; return; }
        u -= Math.Floor(u);
        v = Math.Max(0, Math.Min(1, v));
        int x = Math.Min(diskW - 1, (int)(u * diskW)), y = Math.Min(diskH - 1, (int)((1 - v) * diskH));
        int o = (y * diskW + x) * 4;
        r = diskPixels[o] / 255f; g = diskPixels[o + 1] / 255f; b = diskPixels[o + 2] / 255f; a = diskPixels[o + 3] / 255f;
    }

    static void Fill(Layer layer, float[] buf, double focal, Cam a, Cam b, Cam c)
    {
        double ax = W / 2.0 + focal * a.X / a.Z, ay = H / 2.0 - focal * a.Y / a.Z;
        double bx = W / 2.0 + focal * b.X / b.Z, by = H / 2.0 - focal * b.Y / b.Z;
        double cx = W / 2.0 + focal * c.X / c.Z, cy = H / 2.0 - focal * c.Y / c.Z;
        double det = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
        if (Math.Abs(det) < 1e-9) return;
        int x0 = (int)Math.Max(0, Math.Floor(Math.Min(ax, Math.Min(bx, cx))));
        int x1 = (int)Math.Min(W - 1, Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
        int y0 = (int)Math.Max(0, Math.Floor(Math.Min(ay, Math.Min(by, cy))));
        int y1 = (int)Math.Min(H - 1, Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                // a hair off the middle of the pixel, so none lies on the edge two triangles share and is added twice
                double px = x + 0.5013, py = y + 0.5;
                double l1 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / det;
                double l2 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / det;
                double l3 = 1 - l1 - l2;
                if (l1 < 0 || l2 < 0 || l3 < 0) continue;
                double uu = l1 * a.U + l2 * b.U + l3 * c.U, vv = l1 * a.V + l2 * b.V + l3 * c.V;
                float R = (float)(l1 * a.R + l2 * b.R + l3 * c.R), G = (float)(l1 * a.G + l2 * b.G + l3 * c.G);
                float B = (float)(l1 * a.B + l2 * b.B + l3 * c.B), A = (float)(l1 * a.A + l2 * b.A + l3 * c.A);
                float tex = 1;
                if (layer.Disk)
                {
                    float tr, tg, tb, ta;
                    DiskTexel(uu, vv, out tr, out tg, out tb, out ta);
                    R *= tr; G *= tg; B *= tb; tex = ta;
                }
                else if (layer.Alpha != null)
                {
                    double vr = vv - Math.Floor(vv);
                    if (layer.Wrap) tex = layer.Alpha((float)(uu - Math.Floor(uu)), (float)vr);
                    else tex = layer.Alpha((float)Math.Max(0, Math.Min(1, uu)), (float)(layer.Name.StartsWith("jet") ? vr : Math.Max(0, Math.Min(1, vv))));
                }
                float k = (float)(Math.Max(0, Math.Min(1, A)) * tex);
                int i = (y * W + x) * 3;
                if (layer.Over)
                {
                    float grain = layer.Shade != null ? layer.Shade(uu, vv) : 1f;
                    buf[i] = buf[i] * (1 - k) + Math.Min(1f, R) * grain * k;
                    buf[i + 1] = buf[i + 1] * (1 - k) + Math.Min(1f, G) * grain * k;
                    buf[i + 2] = buf[i + 2] * (1 - k) + Math.Min(1f, B) * grain * k;
                }
                else if (layer.Solid) { buf[i] = R; buf[i + 1] = G; buf[i + 2] = B; }
                else if (layer.Black) { buf[i] *= 1 - k; buf[i + 1] *= 1 - k; buf[i + 2] *= 1 - k; }
                else
                {
                    if (layer.Shade != null) k *= layer.Shade(uu, vv);      // an added picture: black adds nothing
                    buf[i] += R * k; buf[i + 1] += G * k; buf[i + 2] += B * k;
                }
            }
    }
}
