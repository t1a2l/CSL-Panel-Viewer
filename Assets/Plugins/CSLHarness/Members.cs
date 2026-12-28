#if CSL_PRESENT
using System;
using System.Reflection;

namespace CSLHarness
{
    /// <summary>Finds classes and their private parts, in the game and in mods.</summary>
    public static class Members
    {
        public const BindingFlags OfObject = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        public const BindingFlags OfClass = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>A field of an object, also when it is private in a base class.</summary>
        public static FieldInfo Field(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, OfObject | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }

        public static bool IsConcrete(Type type)
        {
            return type.IsClass && !type.IsAbstract && !type.IsGenericTypeDefinition && type.GetConstructor(Type.EmptyTypes) != null;
        }

        /// <summary>The classes of a DLL that can be loaded. Those that need something that is missing are left out.</summary>
        public static Type[] TypesIn(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return Array.FindAll(e.Types, delegate (Type type) { return type != null; });
            }
        }

        /// <summary>Like <see cref="TypesIn"/>, and writes to the log why classes are left out.</summary>
        public static Type[] TypesInMod(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                LogProblems(e.LoaderExceptions);
                return Array.FindAll(e.Types, delegate (Type type) { return type != null; });
            }
        }

        private static void LogProblems(Exception[] problems)
        {
            HarnessLog.Add("Assembly type scan had " + problems.Length + " loader exception(s).");
            for (int i = 0; i < problems.Length; i++)
            {
                Exception problem = problems[i];
                if (problem == null) continue;
                HarnessLog.Add("Type load [" + i + "]: " + problem.GetType().Name + ": " + problem.Message);

                Exception inner = problem.InnerException;
                if (inner != null)
                {
                    HarnessLog.Add("  Inner exception: " + inner.GetType().Name + ": " + inner.Message);
                    if (!string.IsNullOrEmpty(inner.StackTrace)) HarnessLog.Add("  Inner stack: " + inner.StackTrace);
                }
                if (!string.IsNullOrEmpty(problem.StackTrace)) HarnessLog.Add("  Stack: " + problem.StackTrace);
            }
        }
    }
}
#endif
