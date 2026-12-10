using System;
using System.Reflection;

public static class Check
{
    public static void True(bool ok, string what)
    {
        if (!ok) throw new Exception("expected: " + what);
    }

    public static void Near(double actual, double expected, double tolerance)
    {
        if (double.IsNaN(actual) || Math.Abs(actual - expected) > tolerance)
            throw new Exception("got " + actual.ToString("R") + ", wanted " + expected.ToString("R"));
    }
}

// Runs every public static void method of every type whose name ends in "Tests".
public static class TestRunner
{
    public static int Main(string[] args)
    {
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        TestPaths.Root = args.Length > 0 ? args[0] : ".";
        int passed = 0, failed = 0;
        foreach (Type t in Assembly.GetExecutingAssembly().GetTypes())
        {
            if (!t.Name.EndsWith("Tests")) continue;
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (m.GetParameters().Length != 0 || m.ReturnType != typeof(void)) continue;
                try { m.Invoke(null, null); passed++; }
                catch (TargetInvocationException e)
                {
                    failed++;
                    Console.WriteLine("FAIL " + t.Name + "." + m.Name + ": " + e.InnerException.Message);
                }
            }
        }
        Console.WriteLine("passed " + passed + ", failed " + failed);
        return failed == 0 && passed > 0 ? 0 : 1;
    }
}

public static class TestPaths
{
    public static string Root = ".";
}
