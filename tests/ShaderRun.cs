using System;
using System.CodeDom.Compiler;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Hlsl;
using Microsoft.CSharp;
using PhoenixSky;

// The star shader's own text, turned into C# and run: what it draws can be measured here, without Unity and without a graphics card. A few
// replacements are enough, because its types and functions are there under the same names (Hlsl, below). It works in doubles, and one pixel
// at a time: how much a value changes from pixel to pixel (fwidth) is told beforehand, by Fn.Pixel.
public sealed class ShaderRun
{
    static ShaderRun now;
    readonly Type type;
    readonly Func<V2F, F4> frag;
    readonly Func<F3, double> noise;
    readonly Func<F3, double, double> melting;
    readonly Func<V2F, F4> hides;

    // the shader as it is in the project
    public static ShaderRun Now
    {
        get { return now ?? (now = new ShaderRun(File.ReadAllText(Path.Combine(TestPaths.Root, "unity", "Assets", "Shaders", "PhoenixStar.shader")))); }
    }

    ShaderRun(string shader)
    {
        CompilerParameters how = new CompilerParameters { GenerateInMemory = true, CompilerOptions = "/optimize+" };
        how.ReferencedAssemblies.Add(typeof(F4).Assembly.Location);
        CompilerResults made = new CSharpCodeProvider().CompileAssemblyFromSource(how, InCSharp(shader));
        foreach (CompilerError e in made.Errors)
            if (!e.IsWarning) throw new Exception("the star shader's text could not be turned into C#: " + e.ErrorText + " (line " + e.Line + ")");
        type = made.CompiledAssembly.GetType("StarShader");
        frag = (Func<V2F, F4>)Delegate.CreateDelegate(typeof(Func<V2F, F4>), type.GetMethod("frag"));
        noise = (Func<F3, double>)Delegate.CreateDelegate(typeof(Func<F3, double>), type.GetMethod("noise"));
        melting = (Func<F3, double, double>)Delegate.CreateDelegate(typeof(Func<F3, double, double>), type.GetMethod("melting"));
        MethodInfo depth = type.GetMethod("hides");
        if (depth != null) hides = (Func<V2F, F4>)Delegate.CreateDelegate(typeof(Func<V2F, F4>), depth);
    }

    static string InCSharp(string shader)
    {
        int from = shader.IndexOf("#define SPOTS 16"), to = shader.IndexOf("ENDCG");
        string s = shader.Substring(from, to - from).Replace("#define SPOTS 16", "const int SPOTS = 16;");
        s = Regex.Replace(s, @"struct v2f.*?return o;\s*\}", "", RegexOptions.Singleline);         // the corners of the square are Unity's
        s = Regex.Replace(s, @"^            v2f \w+\(.*?return o;\s*\}", "", RegexOptions.Singleline | RegexOptions.Multiline);
        s = s.Replace("float4 _Spot[SPOTS];", "public static F4[] _Spot = new F4[16];");
        s = Regex.Replace(s, @"^(\s*)float4 (_\w+(?:, _\w+)*);", "$1public static F4 $2;", RegexOptions.Multiline);
        s = Regex.Replace(s, @"^(\s*)float (_\w+);", "$1public static double $2;", RegexOptions.Multiline);
        s = s.Replace("float4 a[2], b[2], g[2];", "F4[] a = new F4[2], b = new F4[2], g = new F4[2];");
        s = s.Replace("corners(i, low, high);", "corners(i, out low, out high);");
        s = Regex.Replace(s, @"corners\((base[^,]*), (\w\[0\]), (\w\[1\])\)", "corners($1, out $2, out $3)");
        s = Regex.Replace(s, @"sincos\(([^;]*), (\w+), (\w+)\);", "sincos($1, out $2, out $3);");
        s = Regex.Replace(s, @"(= covering\([^;]*?), (\w+), (\w+), (\w+)\)(?=[,;])", "$1, out $2, out $3, out $4)");
        s = Regex.Replace(s, @"\[(unroll|branch|loop)\]", "");
        s = s.Replace(" : SV_Target", "").Replace("v2f i", "V2F i");
        s = Regex.Replace(s, @"^            (float[234]?|void) (\w+)\(", "            public static $1 $2(", RegexOptions.Multiline);
        s = Regex.Replace(s, @"\bfloat([234]) (?=\w)", "F$1 ");
        s = Regex.Replace(s, @"\bfloat (?=\w)", "double ");
        s = Regex.Replace(s, @"\bbase\b", "@base");
        // (C# does not let an inner block use a name that the block round it uses further down)
        s = s.Replace("double froth = noise(n * 46", "double froth1 = noise(n * 46").Replace("(froth - 0.5) * 0.26 * _Grain.y", "(froth1 - 0.5) * 0.26 * _Grain.y");
        return "using System;\nusing Hlsl;\npublic class StarShader : Fn\n{\n" + s + "\n}\n";
    }

    // what the plugin hands to the shader before it draws (StarShaderPool.Draw)
    public void Give(StarUniforms u)
    {
        foreach (string name in new[] { "Colour", "Tint", "Shape", "Face", "Corona", "Motion", "Skins", "East", "Pole", "Front", "Grain", "Marks", "Veil", "Spun", "Pull" })
            type.GetField("_" + name).SetValue(null, Four((float[])typeof(StarUniforms).GetField(name).GetValue(u)));
        F4[] spots = new F4[16];
        for (int i = 0; i < spots.Length; i++) spots[i] = Four(u.Spot[i]);
        type.GetField("_Spot").SetValue(null, spots);
        type.GetField("_SpotCount").SetValue(null, (double)u.SpotCount);
        type.GetField("_Shear").SetValue(null, (double)u.Shear);
        if (type.GetField("_Part") != null) Part = 0;
        Go(new LightGoes { Later = 1 }, true);
    }

    // For a light painted in two goes: how much of it the other go has, and that once more if it is yet to come. As the plugin sets it from LightGoes.
    public void Go(LightGoes goes, bool last)
    {
        FieldInfo other = type.GetField("_Other");
        if (other == null && goes.Later < 1) throw new Exception("expected: a star's light can be painted in two goes");
        if (other != null) other.SetValue(null, last ? new F4(1 - goes.Later, 0, 0, 0) : new F4(goes.Later, goes.Later, 0, 0));
    }

    // which of its turns it draws: 0 the whole star at once, 1 the light round it, 2 its face
    public double Part
    {
        set
        {
            FieldInfo part = type.GetField("_Part");
            if (part == null) throw new Exception("expected: the star is drawn in two turns");
            part.SetValue(null, value);
        }
    }

    static F4 Four(float[] a) { return new F4(a[0], a[1], a[2], a[3]); }

    // the pixel that looks past the star's middle at "impact" radii, "angle" round from the right to the top, from "away" radii off
    public F4 At(double away, double impact, double angle)
    {
        return frag(Looking(away, impact, angle));
    }

    // the pixel so far to the right and up of the star's middle, as tangents
    public F4 Aside(double right, double up) { return frag(new V2F { look = new F2(right, up) }); }

    static V2F Looking(double away, double impact, double angle)
    {
        double sine = Math.Min(0.999, impact / away), side = sine / Math.Sqrt(1 - sine * sine);
        return new V2F { look = new F2(side * Math.Cos(angle), side * Math.Sin(angle)) };
    }

    // whether the star leaves its depth in that pixel, by which others hide what is behind it
    public bool Deep(double away, double impact, double angle)
    {
        if (hides == null) throw new Exception("expected: the star leaves its depth");
        Fn.Clipped = false;
        hides(Looking(away, impact, angle));
        return !Fn.Clipped;
    }

    // how bright that is on the screen, 0..1
    public static double Light(F4 c) { return 0.30 * Fn.saturate(c.x) + 0.59 * Fn.saturate(c.y) + 0.11 * Fn.saturate(c.z); }

    public double Noise(F3 p) { return noise(p); }
    public double Melting(F3 p, double change) { return melting(p, change); }
}

// as much of the shader language as the star shader uses
namespace Hlsl
{
    public struct F2
    {
        public double x, y;
        public F2(double a, double b) { x = a; y = b; }
        public static implicit operator F2(double v) { return new F2(v, v); }
        public static F2 operator +(F2 a, F2 b) { return new F2(a.x + b.x, a.y + b.y); }
        public static F2 operator -(F2 a, F2 b) { return new F2(a.x - b.x, a.y - b.y); }
        public static F2 operator *(F2 a, F2 b) { return new F2(a.x * b.x, a.y * b.y); }
        public static F2 operator /(F2 a, F2 b) { return new F2(a.x / b.x, a.y / b.y); }
        public F4 xyxy { get { return new F4(x, y, x, y); } }
        public F4 xxyy { get { return new F4(x, x, y, y); } }
    }

    public struct F3
    {
        public double x, y, z;
        public F3(double a, double b, double c) { x = a; y = b; z = c; }
        public static implicit operator F3(double v) { return new F3(v, v, v); }
        public static F3 operator +(F3 a, F3 b) { return new F3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static F3 operator -(F3 a, F3 b) { return new F3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static F3 operator *(F3 a, F3 b) { return new F3(a.x * b.x, a.y * b.y, a.z * b.z); }
        public static F3 operator /(F3 a, F3 b) { return new F3(a.x / b.x, a.y / b.y, a.z / b.z); }
        public double r { get { return x; } }
        public double g { get { return y; } }
        public double b { get { return z; } }
        public F3 zxy { get { return new F3(z, x, y); } }
        public F3 rgb { get { return this; } }
        public F2 xy { get { return new F2(x, y); } }
    }

    public struct F4
    {
        public double x, y, z, w;
        public F4(double a, double b, double c, double d) { x = a; y = b; z = c; w = d; }
        public static implicit operator F4(double v) { return new F4(v, v, v, v); }
        public static F4 operator +(F4 a, F4 b) { return new F4(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w); }
        public static F4 operator -(F4 a, F4 b) { return new F4(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w); }
        public static F4 operator *(F4 a, F4 b) { return new F4(a.x * b.x, a.y * b.y, a.z * b.z, a.w * b.w); }
        public static F4 operator /(F4 a, F4 b) { return new F4(a.x / b.x, a.y / b.y, a.z / b.z, a.w / b.w); }
        public double r { get { return x; } }
        public double g { get { return y; } }
        public double b { get { return z; } }
        public F3 xyz { get { return new F3(x, y, z); } }
        public F3 rgb { get { return new F3(x, y, z); } }
        public F2 xy { get { return new F2(x, y); } }
        public F2 xz { get { return new F2(x, z); } }
        public F2 yw { get { return new F2(y, w); } }
        public double this[int i] { get { return i == 0 ? x : i == 1 ? y : i == 2 ? z : w; } }
    }

    public class V2F { public F2 look; }

    public class Fn
    {
        public static double Pixel = 1e-3;
        public static double fwidth(double v) { return Pixel; }
        public static bool Clipped;
        public static void clip(double v) { if (v < 0) Clipped = true; }
        public static F2 float2(double a, double b) { return new F2(a, b); }
        public static F3 float3(double a, double b, double c) { return new F3(a, b, c); }
        public static F3 float3(F2 a, double c) { return new F3(a.x, a.y, c); }
        public static F4 float4(double a, double b, double c, double d) { return new F4(a, b, c, d); }
        public static F4 float4(F3 a, double d) { return new F4(a.x, a.y, a.z, d); }
        public static double floor(double v) { return Math.Floor(v); }
        public static F3 floor(F3 v) { return new F3(Math.Floor(v.x), Math.Floor(v.y), Math.Floor(v.z)); }
        public static double frac(double v) { return v - Math.Floor(v); }
        public static F2 frac(F2 v) { return new F2(frac(v.x), frac(v.y)); }
        public static F4 frac(F4 v) { return new F4(frac(v.x), frac(v.y), frac(v.z), frac(v.w)); }
        public static double fmod(double a, double b) { return a - b * Math.Truncate(a / b); }
        public static double lerp(double a, double b, double t) { return a + (b - a) * t; }
        public static F2 lerp(F2 a, F2 b, double t) { return a + (b - a) * t; }
        public static F3 lerp(F3 a, F3 b, double t) { return a + (b - a) * t; }
        public static F4 lerp(F4 a, F4 b, double t) { return a + (b - a) * t; }
        public static double min(double a, double b) { return Math.Min(a, b); }
        public static double max(double a, double b) { return Math.Max(a, b); }
        public static F3 min(F3 a, F3 b) { return new F3(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z)); }
        public static F3 max(F3 a, F3 b) { return new F3(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z)); }
        public static double abs(double a) { return Math.Abs(a); }
        public static F3 abs(F3 a) { return new F3(Math.Abs(a.x), Math.Abs(a.y), Math.Abs(a.z)); }
        public static double sqrt(double a) { return Math.Sqrt(a); }
        public static double exp(double a) { return Math.Exp(a); }
        public static double log(double a) { return Math.Log(a); }
        public static double sin(double a) { return Math.Sin(a); }
        public static F3 sin(F3 a) { return new F3(Math.Sin(a.x), Math.Sin(a.y), Math.Sin(a.z)); }
        public static double cos(double a) { return Math.Cos(a); }
        public static double atan2(double a, double b) { return Math.Atan2(a, b); }
        public static void sincos(double a, out double s, out double c) { s = Math.Sin(a); c = Math.Cos(a); }
        public static double pow(double a, double b) { return Math.Pow(a, b); }
        public static F3 pow(F3 a, double b) { return new F3(Math.Pow(a.x, b), Math.Pow(a.y, b), Math.Pow(a.z, b)); }
        public static double saturate(double a) { return a > 0 ? (a < 1 ? a : 1) : 0; }
        public static F3 saturate(F3 a) { return new F3(saturate(a.x), saturate(a.y), saturate(a.z)); }
        public static double clamp(double v, double a, double b) { return Math.Min(Math.Max(v, a), b); }
        public static double step(double e, double v) { return v >= e ? 1 : 0; }
        public static double smoothstep(double a, double b, double x) { double t = saturate((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        public static double dot(F2 a, F2 b) { return a.x * b.x + a.y * b.y; }
        public static double dot(F3 a, F3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static double length(F2 a) { return Math.Sqrt(dot(a, a)); }
        public static double length(F3 a) { return Math.Sqrt(dot(a, a)); }
        public static F3 normalize(F3 a) { return a / length(a); }
        public static F3 cross(F3 a, F3 b) { return new F3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
    }
}
