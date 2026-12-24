using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

// Three things StellarEffects does that the pack's configs cannot put right, asked for by the PHOENIX_STELLAR node. Its
// magnetar is sized to be seen from far off, and close in filled the sky with white: the nearer the camera is, the smaller
// its beams, field and glare are drawn. And it points an evaporation tail by the body's velocity against whatever the active
// craft flies round, not against the body's own star, so the tail swung with where you were: its yaw and pitch are set to
// turn it away from the star. And the haze round a comet, made to be seen from far off, washed out the sky from within it
// and turned to grain: it is thinned, and its tail drawn shorter, by how near the camera is. StellarEffects reads its
// settings as the map's camera starts to draw; they are changed just before and put back just after, so that its own
// editor never shows or saves these values.
namespace PhoenixSky
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class StellarFix : MonoBehaviour
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        class Shrink { public string Body; public double Whole, Least, Beam, Field; }
        class Tail { public string Body; public double Lag; }
        class Haze { public string Body; public double Near, Far, Share, Tail, Reach; }

        // one of StellarEffects' lists of effects, and the fields of its entries
        class Effects
        {
            public PropertyInfo Manager, List;
            public FieldInfo Body, Target;
            public FieldInfo[] Values;

            public IList Entries()
            {
                object manager = Manager.GetValue(null, null);
                return manager == null || (manager is UnityEngine.Object && (UnityEngine.Object)manager == null) ? null : List.GetValue(manager, null) as IList;
            }
        }

        struct Kept { public object Entry; public FieldInfo Field; public object Value; }

        readonly List<Shrink> shrinks = new List<Shrink>();
        readonly List<Tail> tails = new List<Tail>();
        readonly List<Haze> hazes = new List<Haze>();
        readonly List<Kept> kept = new List<Kept>();
        readonly ErrorStreak errors = new ErrorStreak(30);
        Effects stars, planets, comae;
        bool hooked;

        void Start()
        {
            DontDestroyOnLoad(gameObject);
            try
            {
                Assembly mod = Installed();
                if (mod == null || !Read()) return;
                Version version = mod.GetName().Version;
                if (shrinks.Count > 0)
                    Patches.Fit("the magnetar fills the sky with white close in", delegate
                    {
                        stars = Find(mod, "NeutronStars.NeutronStar", "Stars", "Radius", "BeamLength", "BeamWidth", "FieldExtent", "GlareSize",
                                     "BeamBrightness", "FieldBrightness");
                    });
                if (tails.Count > 0)
                    Patches.Fit("evaporation tails point by the craft's velocity", delegate
                    {
                        // every version from 1.3 to 1.5 points them the same way; a later one may have changed it
                        if (version.Major != 1 || version.Minor < 3 || version.Minor > 5)
                            throw new Exception("not made for StellarEffects " + version);
                        planets = Find(mod, "Evaporation.Evaporation", "Planets", "TailYaw", "TailPitch");
                    });
                if (hazes.Count > 0)
                    Patches.Fit("the haze round a comet is grain from within it", delegate
                    {
                        comae = Find(mod, "Evaporation.Evaporation", "Planets", "Radius", "Brightness", "TailLength");
                    });
                if (stars == null && planets == null && comae == null) return;
                Camera.onPreCull += Before;
                Camera.onPostRender += After;
                hooked = true;
                Debug.Log("[PhoenixSky] StellarEffects " + version + ": " + (stars == null ? 0 : shrinks.Count) + " magnetar drawn smaller close in, "
                          + (planets == null ? 0 : tails.Count) + " tail(s) turned away from their star, "
                          + (comae == null ? 0 : hazes.Count) + " haze(s) thinned from within");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PhoenixSky] left as it is: StellarEffects' magnetar, tails and hazes (" + e.Message + ")");
            }
        }

        void OnDestroy()
        {
            if (!hooked) return;
            Camera.onPreCull -= Before;
            Camera.onPostRender -= After;
            Restore();
        }

        static Assembly Installed()
        {
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                if (a.name == "StellarEffects") return a.assembly;
            return null;
        }

        bool Read()
        {
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHOENIX_STELLAR"))
            {
                foreach (ConfigNode s in n.GetNodes("SHRINK_NEAR"))
                    if (s.HasValue("body"))
                        shrinks.Add(new Shrink
                        {
                            Body = s.GetValue("body").Trim(),
                            Whole = Number(s, "whole", 6700),
                            Least = Number(s, "least", 0.002),
                            Beam = Number(s, "beam", 0.75),
                            Field = Number(s, "field", 0.3)
                        });
                foreach (ConfigNode t in n.GetNodes("TAIL"))
                    if (t.HasValue("body")) tails.Add(new Tail { Body = t.GetValue("body").Trim(), Lag = Number(t, "lag", 8) });
                foreach (ConfigNode h in n.GetNodes("HAZE_NEAR"))
                    if (h.HasValue("body"))
                        hazes.Add(new Haze
                        {
                            Body = h.GetValue("body").Trim(),
                            Near = Number(h, "near", 50),
                            Far = Number(h, "far", 3000),
                            Share = Number(h, "haze", 0.1),
                            Tail = Number(h, "tail", 6000),
                            Reach = Number(h, "reach", 6)
                        });
            }
            return shrinks.Count > 0 || tails.Count > 0 || hazes.Count > 0;
        }

        static double Number(ConfigNode n, string key, double fallback)
        {
            double v;
            return n.HasValue(key) && double.TryParse(n.GetValue(key).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        static Effects Find(Assembly mod, string kind, string list, params string[] values)
        {
            Type manager = mod.GetType("StellarEffects." + kind + "Manager", false), entry = mod.GetType("StellarEffects." + kind + "Definition", false);
            if (manager == null || entry == null) throw new Exception("another kind of StellarEffects");
            Effects found = new Effects
            {
                Manager = manager.GetProperty("Instance", Any),
                List = manager.GetProperty(list, Any),
                Body = Patches.Field(entry, "Body", typeof(string)),
                Target = Patches.Field(entry, "Target", typeof(CelestialBody)),
                Values = new FieldInfo[values.Length]
            };
            if (found.Manager == null || found.List == null) throw new Exception("no list of " + list + " in " + manager.Name);
            for (int i = 0; i < values.Length; i++) found.Values[i] = Patches.Field(entry, values[i], typeof(float));
            return found;
        }

        static bool IsSkyCamera(Camera cam)
        {
            return ScaledCamera.Instance != null && cam == ScaledCamera.Instance.cam;
        }

        void Before(Camera cam)
        {
            if (cam == null || !IsSkyCamera(cam)) return;
            try
            {
                Restore();
                if (stars != null) ShrinkStars(cam);
                if (planets != null) TurnTails();
                if (comae != null) ThinHazes(cam);
                errors.Succeeded();
            }
            catch (Exception e)
            {
                Restore();
                if (errors.Failed()) return;            // a single bad frame is forgiven
                Camera.onPreCull -= Before;
                Debug.LogError("[PhoenixSky] left as it is: StellarEffects' magnetar, tails and hazes: " + e);
            }
        }

        void After(Camera cam)
        {
            if (kept.Count > 0 && IsSkyCamera(cam)) Restore();
        }

        void Restore()
        {
            for (int i = kept.Count - 1; i >= 0; i--) kept[i].Field.SetValue(kept[i].Entry, kept[i].Value);
            kept.Clear();
        }

        void Set(object entry, FieldInfo field, double value)
        {
            kept.Add(new Kept { Entry = entry, Field = field, Value = field.GetValue(entry) });
            field.SetValue(entry, (float)value);
        }

        void ShrinkStars(Camera cam)
        {
            IList entries = stars.Entries();
            if (entries == null) return;
            foreach (object entry in entries)
            {
                CelestialBody body = stars.Target.GetValue(entry) as CelestialBody;
                if (body == null || body.scaledBody == null) continue;
                Shrink shrink = ShrinkFor(stars.Body.GetValue(entry) as string);
                if (shrink == null) continue;
                double size = StellarMath.SizeShown(Away(cam, body, (float)stars.Values[0].GetValue(entry)), shrink.Whole, shrink.Least);
                for (int i = 1; i <= 4; i++) Set(entry, stars.Values[i], (float)stars.Values[i].GetValue(entry) * size);
                Set(entry, stars.Values[5], (float)stars.Values[5].GetValue(entry) * StellarMath.LightFor(size, shrink.Beam));
                Set(entry, stars.Values[6], (float)stars.Values[6].GetValue(entry) * StellarMath.LightFor(size, shrink.Field));
            }
        }

        // how far the camera is from the body's middle, in the effect's own radii
        static double Away(Camera cam, CelestialBody body, float own)
        {
            double radius = (own > 0 ? own : body.Radius) * ScaledSpace.InverseScaleFactor;
            return (body.scaledBody.transform.position - cam.transform.position).magnitude / radius;
        }

        void ThinHazes(Camera cam)
        {
            IList entries = comae.Entries();
            if (entries == null) return;
            foreach (object entry in entries)
            {
                CelestialBody body = comae.Target.GetValue(entry) as CelestialBody;
                if (body == null || body.scaledBody == null) continue;
                Haze haze = HazeFor(comae.Body.GetValue(entry) as string);
                if (haze == null) continue;
                double away = Away(cam, body, (float)comae.Values[0].GetValue(entry));
                Set(entry, comae.Values[1], (float)comae.Values[1].GetValue(entry) * StellarMath.NearShare(away, haze.Near, haze.Far, haze.Share, 2));
                Set(entry, comae.Values[2], StellarMath.TailShown((float)comae.Values[2].GetValue(entry), away, haze.Tail, haze.Reach));
            }
        }

        void TurnTails()
        {
            IList entries = planets.Entries();
            if (entries == null) return;
            foreach (object entry in entries)
            {
                CelestialBody body = planets.Target.GetValue(entry) as CelestialBody;
                if (body == null || body.scaledBody == null || body.orbit == null) continue;
                Tail tail = TailFor(planets.Body.GetValue(entry) as string);
                CelestialBody parent = body.referenceBody;
                if (tail == null || parent == null || parent == body || parent.scaledBody == null) continue;
                // what StellarEffects itself is about to work from
                Vector3 toParent = parent.scaledBody.transform.position - body.scaledBody.transform.position;
                Vector3 velocity = (Vector3)(Planetarium.Rotation * body.orbit.GetVel());
                Vec3d to = Of(toParent), axis = StellarMath.OtherAxis(Of(velocity), to);
                // and where the tail should go, from the body's own orbit
                Vec3d want = StellarMath.TailDirection(Of(body.orbit.pos.xzy), Of(body.orbit.vel.xzy), tail.Lag);
                double yaw, pitch;
                if (!StellarMath.TurnTo(axis, to, want, out yaw, out pitch)) continue;
                Set(entry, planets.Values[0], yaw);
                Set(entry, planets.Values[1], pitch);
            }
        }

        static Vec3d Of(Vector3 v) { return new Vec3d(v.x, v.y, v.z); }
        static Vec3d Of(Vector3d v) { return new Vec3d(v.x, v.y, v.z); }

        Shrink ShrinkFor(string body)
        {
            foreach (Shrink s in shrinks) if (s.Body == body) return s;
            return null;
        }

        Haze HazeFor(string body)
        {
            foreach (Haze h in hazes) if (h.Body == body) return h;
            return null;
        }

        Tail TailFor(string body)
        {
            foreach (Tail t in tails) if (t.Body == body) return t;
            return null;
        }
    }
}
