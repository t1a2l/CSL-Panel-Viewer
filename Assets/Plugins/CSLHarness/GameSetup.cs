#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using ColossalFramework.UI;
using ICities;
using UnityEngine;

namespace CSLHarness
{
    public static class GameSetup
    {
        private static readonly string ManagedPathPref = "CSLHarness.ManagedPath";

        private static bool staticsDone;

        public static string ManagedFolder
        {
            get
            {
                #if UNITY_EDITOR
                    return UnityEditor.EditorPrefs.GetString(ManagedPathPref, string.Empty);
                #else
                    return GameAssemblies.ManagedPath;
                #endif
            }
        }

        public static string GameRoot
        {
            get
            {
                string managed = ManagedFolder;

                if (string.IsNullOrEmpty(managed))
                {
                    throw new InvalidOperationException("CSL Harness: select the game's Cities_Data/Managed folder in CSL Harness > Setup.");
                }

                if (managed.EndsWith("Managed", StringComparison.OrdinalIgnoreCase))
                {
                    managed = Path.GetFullPath(Path.Combine(managed, ".."));
                }

                return managed;
            }
        }

        public static void PrepareStatics()
        {
            if (staticsDone)
            {
                return;
            }

            staticsDone = true;

            LocalePathPatches.Install();
            LocalePathPatches.RedirectUserData();
            FallbackLanguagePatches.Install();

            try
            {
                Type t = typeof(UIView).Assembly.GetType("ColossalFramework.IO.DataLocation");

                if (t == null)
                {
                    HarnessLog.Add("DataLocation type not found; skipped editor-flag setup.");
                    return;
                }

                BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                bool done = false;

                foreach (MethodInfo m in t.GetMethods(flags))
                {
                    ParameterInfo[] ps = m.GetParameters();

                    if (m.Name.IndexOf("editor", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    if (ps.Length != 1 || ps[0].ParameterType != typeof(bool))
                    {
                        continue;
                    }

                    m.Invoke(null, new object[] { false });
                    HarnessLog.Add("DataLocation." + m.Name + "(false) called.");
                    done = true;
                }

                if (!done)
                {
                    foreach (PropertyInfo p in t.GetProperties(flags))
                    {
                        if (p.Name.IndexOf("editor", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            continue;
                        }

                        if (p.PropertyType != typeof(bool))
                        {
                            continue;
                        }

                        MethodInfo setter = p.GetSetMethod(true);

                        if (setter == null)
                        { 
                            continue; 
                        }

                        setter.Invoke(null, new object[] { false });
                        HarnessLog.Add("DataLocation." + p.Name + " = false.");
                        done = true;
                    }
                }

                if (!done)
                { 
                    HarnessLog.Add("No editor-flag setter found on DataLocation; see HarnessApiDump.txt."); 
                }
            }
            catch (Exception e)
            {
                Exception inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                HarnessLog.Add("Editor-flag setup failed: " + inner.GetType().Name + ": " + inner.Message);
            }
        }

        public static void WriteApiDump()
        {
            try
            {
                string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../HarnessApiDump.txt"));
                StringBuilder sb = new StringBuilder();

                sb.AppendLine("Unity " + Application.unityVersion);

                Assembly colossal = typeof(UIView).Assembly;
                Assembly icities = typeof(UIHelperBase).Assembly;

                sb.AppendLine("Colossal assembly: " + colossal.FullName);
                sb.AppendLine("ICities assembly: " + icities.FullName);

                string[] colossalTypes = new string[]
                {
                    "UIView", "UIPanel", "UIButton", "UICheckBox", "UISlider", "UITextField",
                    "UIDragHandle", "UIFont", "UIDynamicFont", "UITextureAtlas", "SpriteInfo",
                    "DataLocation", "LocaleManager"
                };

                foreach (string name in colossalTypes)
                {
                    foreach (Type t in Find(colossal, name))
                    {
                        DumpType(sb, t);
                    }
                }

                foreach (Type t in Find(icities, "UIHelperBase"))
                { 
                    DumpType(sb, t); 
                }

                sb.AppendLine();
                sb.AppendLine("== all types in the ICities assembly");

                foreach (Type t in SafeTypes(icities))
                { 
                    sb.AppendLine("  " + t.FullName); 
                }

                sb.AppendLine();
                sb.AppendLine("== native (InternalCall) methods in the Colossal assembly");
                sb.AppendLine("  (implemented inside the game's custom Unity build; a stock editor lacks them)");

                BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

                foreach (Type t in SafeTypes(colossal))
                {
                    try
                    {
                        foreach (MethodInfo m in t.GetMethods(all))
                        {
                            if ((m.GetMethodImplementationFlags() & MethodImplAttributes.InternalCall) != 0)
                            { 
                                sb.AppendLine("  " + t.FullName + "." + m.Name); 
                            }
                        }
                    }
                    catch (Exception)
                    {
                    }
                }

                File.WriteAllText(path, sb.ToString());
                HarnessLog.Add("API dump written to " + path);
            }
            catch (Exception e)
            {
                HarnessLog.Add("API dump failed: " + e.Message);
            }
        }

        static Type[] SafeTypes(Assembly a)
        {
            try
            {
                return a.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return Array.FindAll(e.Types, delegate(Type t) { return t != null; });
            }
        }

        static List<Type> Find(Assembly a, string shortName)
        {
            List<Type> list = new List<Type>();

            foreach (Type t in SafeTypes(a))
            {
                if (t.Name == shortName)
                { 
                    list.Add(t); 
                }
            }

            return list;
        }

        static void DumpType(StringBuilder sb, Type t)
        {
            sb.AppendLine();
            sb.AppendLine("== " + t.FullName + " : " + (t.BaseType != null ? t.BaseType.Name : "-"));

            BindingFlags f = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            foreach (FieldInfo x in t.GetFields(f))
            { 
                sb.AppendLine("  field " + (x.IsStatic ? "static " : "") + x.FieldType.Name + " " + x.Name); 
            }

            foreach (PropertyInfo x in t.GetProperties(f))
            { 
                sb.AppendLine("  prop " + x.PropertyType.Name + " " + x.Name + (x.CanRead ? " get" : "") + (x.CanWrite ? " set" : "")); 
            }

            foreach (MethodInfo x in t.GetMethods(f))
            {
                if (x.IsSpecialName)
                { 
                    continue; 
                }

                List<string> ps = new List<string>();

                foreach (ParameterInfo p in x.GetParameters())
                { 
                    ps.Add(p.ParameterType.Name + " " + p.Name); 
                }

                sb.AppendLine("  method " + (x.IsStatic ? "static " : "") + x.ReturnType.Name + " " + x.Name + "(" + string.Join(", ", ps.ToArray()) + ")");
            }
        }
    }
}
#endif
