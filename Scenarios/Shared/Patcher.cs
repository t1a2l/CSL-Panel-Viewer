using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Puts all the patches of the sample city on the game's methods, under one Harmony name.
    /// A patch that cannot be put in place is logged as "not patched", and the others still are.</summary>
    static class Patcher
    {
        static readonly Harmony harmony = new Harmony("CSLScenario");

        /// <summary>The patch runs before the game's method. It answers false when the method must not run.</summary>
        public static void Before(MethodBase method, Type type, string patch, int priority = Priority.Normal)
        {
            Patch(method, type, patch, own => harmony.Patch(method, prefix: new HarmonyMethod(own) { priority = priority }));
        }

        /// <summary>The patch runs after the game's method, and can change its result.</summary>
        public static void After(MethodBase method, Type type, string patch)
        {
            Patch(method, type, patch, own => harmony.Patch(method, postfix: new HarmonyMethod(own)));
        }

        /// <summary>The patch changes the instructions of the game's method.</summary>
        public static void Rewrite(MethodBase method, Type type, string patch)
        {
            Patch(method, type, patch, own => harmony.Patch(method, transpiler: new HarmonyMethod(own)));
        }

        /// <summary>The method does nothing.</summary>
        public static void Skip(MethodBase method, int priority = Priority.Normal)
        {
            Before(method, typeof(Patcher), nameof(DoNothing), priority);
        }

        /// <summary>The method always answers true.</summary>
        public static void AnswerYes(MethodBase method)
        {
            Before(method, typeof(Patcher), nameof(Yes));
        }

        /// <summary>The method always answers false.</summary>
        public static void AnswerNo(MethodBase method)
        {
            Before(method, typeof(Patcher), nameof(No));
        }

        /// <summary>Errors of the method are not shown. Only for methods that must fail here, say why where this is used.</summary>
        public static void IgnoreErrors(MethodBase method)
        {
            Patch(method, typeof(Patcher), nameof(NoError), own => harmony.Patch(method, finalizer: new HarmonyMethod(own)));
        }

        /// <summary>The methods with these names that the class has itself, without those of the class it is based on.
        /// Names it does not have are left out.</summary>
        public static IEnumerable<MethodInfo> Methods(Type type, params string[] names)
        {
            return type.GetMethods(All | BindingFlags.DeclaredOnly).Where(m => names.Contains(m.Name));
        }

        static void Patch(MethodBase method, Type type, string patch, Action<MethodInfo> put)
        {
            try
            {
                if (method == null) throw new MissingMethodException("the game has no such method");
                put(type.GetMethod(patch, All) ?? throw new MissingMethodException(type.Name, patch));
            }
            catch (Exception e)
            {
                var target = method == null ? "" : method.DeclaringType.Name + "." + method.Name + " ";
                Log("not patched " + target + "with " + type.Name + "." + patch + ": " + e.Message);
            }
        }

        static bool DoNothing()
        {
            return false;
        }

        static bool Yes(ref bool __result)
        {
            __result = true;
            return false;
        }

        static bool No(ref bool __result)
        {
            __result = false;
            return false;
        }

        static Exception NoError()
        {
            return null;
        }
    }
}
