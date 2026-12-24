using System;
using System.Reflection;
using UnityEngine;

namespace PhoenixSky
{
    // Adds to methods of the game and of other mods with Harmony, which every game with Kopernicus has. Harmony and the mods
    // are found by name: nothing here needs any of them to load. Each addition stands alone. One whose method is missing or
    // has changed says so once in the log, and all the others still work.
    static class Patches
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static object harmony;
        static MethodInfo patch;
        static ConstructorInfo wrap;

        // a class of any mod that is loaded, or null
        public static Type Class(string name)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type found = a.GetType(name, false);
                if (found != null) return found;
            }
            return null;
        }

        // Does one correction's preparations. "what" is what stays wrong if they fail.
        public static bool Fit(string what, Action preparations)
        {
            try
            {
                preparations();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PhoenixSky] left as it is: " + what + " (" + e.Message + ")");
                return false;
            }
        }

        // a field that has to be there, and has to hold this
        public static FieldInfo Field(Type type, string name, Type holds)
        {
            FieldInfo field = type.GetField(name, Any);
            if (field == null || !holds.IsAssignableFrom(field.FieldType)) throw new Exception("no " + name + " in " + type.Name);
            return field;
        }

        public static MethodInfo Method(Type type, string name, int parameters)
        {
            foreach (MethodInfo m in type.GetMethods(Any))
                if (m.Name == name && m.GetParameters().Length == parameters) return m;
            throw new Exception("no " + name + " in " + type.Name);
        }

        // Has "ours", a static method of "from", run each time after that method.
        public static void After(MethodInfo method, Type from, string ours) { Add(method, from, ours, 2); }

        // Has "ours" run each time before that method: it can change the arguments (named __0, __1, ... by Harmony).
        public static void Before(MethodInfo method, Type from, string ours) { Add(method, from, ours, 1); }

        // Has "ours" run after that method even if it, or another addition, threw.
        public static void Finally(MethodInfo method, Type from, string ours) { Add(method, from, ours, 4); }

        static void Add(MethodInfo method, Type from, string ours, int where)
        {
            if (patch == null) FindHarmony();
            if (where >= patch.GetParameters().Length) throw new Exception("another kind of Harmony");
            MethodInfo added = from.GetMethod(ours, BindingFlags.Static | BindingFlags.NonPublic);
            if (added == null) throw new Exception("no " + ours + " in " + from.Name);
            object[] parts = new object[patch.GetParameters().Length];
            parts[0] = method;
            parts[where] = wrap.Invoke(new object[] { added });    // original, before, after, ...
            try
            {
                patch.Invoke(harmony, parts);
            }
            catch (TargetInvocationException e)
            {
                throw e.InnerException ?? e;
            }
        }

        static void FindHarmony()
        {
            Type type = Class("HarmonyLib.Harmony"), method = Class("HarmonyLib.HarmonyMethod");
            if (type == null || method == null) throw new Exception("no Harmony");
            MethodInfo found = null;
            foreach (MethodInfo m in type.GetMethods())
            {
                ParameterInfo[] p = m.GetParameters();
                if (m.Name == "Patch" && p.Length >= 4 && p[0].ParameterType == typeof(MethodBase) && p[2].Name == "postfix") found = m;
            }
            wrap = method.GetConstructor(new[] { typeof(MethodInfo) });
            if (found == null || wrap == null) throw new Exception("another kind of Harmony");
            harmony = Activator.CreateInstance(type, "PhoenixSky");
            patch = found;
        }
    }
}
