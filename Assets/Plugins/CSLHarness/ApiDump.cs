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
    /// <summary>Writes the members of the game's most used UI classes to HarnessApiDump.txt, to look up what this version of the game has.</summary>
    public static class ApiDump
    {
        private const BindingFlags Declared = Members.OfObject | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private static readonly string[] describedTypes =
        {
            "UIView", "UIPanel", "UIButton", "UICheckBox", "UISlider", "UITextField", "UIDragHandle", "UIFont", "UIDynamicFont",
            "UITextureAtlas", "SpriteInfo", "DataLocation", "LocaleManager"
        };

        public static void Write()
        {
            try
            {
                string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../HarnessApiDump.txt"));
                File.WriteAllText(path, Describe());
                HarnessLog.Add("API dump written to " + path);
            }
            catch (Exception e)
            {
                HarnessLog.Add("API dump failed: " + e.Message);
            }
        }

        private static string Describe()
        {
            Assembly colossal = typeof(UIView).Assembly;
            Assembly icities = typeof(UIHelperBase).Assembly;
            StringBuilder text = new StringBuilder();
            text.AppendLine("Unity " + Application.unityVersion);
            text.AppendLine("Colossal assembly: " + colossal.FullName);
            text.AppendLine("ICities assembly: " + icities.FullName);

            foreach (string name in describedTypes) DescribeTypes(text, colossal, name);
            DescribeTypes(text, icities, "UIHelperBase");

            text.AppendLine();
            text.AppendLine("== all types in the ICities assembly");
            foreach (Type type in Members.TypesIn(icities)) text.AppendLine("  " + type.FullName);

            text.AppendLine();
            text.AppendLine("== native (InternalCall) methods in the Colossal assembly");
            text.AppendLine("  (implemented inside the game's custom Unity build; a stock editor lacks them)");
            foreach (Type type in Members.TypesIn(colossal)) ListNativeMethods(text, type);
            return text.ToString();
        }

        private static void ListNativeMethods(StringBuilder text, Type type)
        {
            try
            {
                foreach (MethodInfo method in type.GetMethods(Declared))
                {
                    bool isNative = (method.GetMethodImplementationFlags() & MethodImplAttributes.InternalCall) != 0;
                    if (isNative) text.AppendLine("  " + type.FullName + "." + method.Name);
                }
            }
            catch (Exception e)
            {
                text.AppendLine("  " + type.FullName + ": " + e.Message);
            }
        }

        private static void DescribeTypes(StringBuilder text, Assembly assembly, string shortName)
        {
            foreach (Type type in Members.TypesIn(assembly))
            {
                if (type.Name == shortName) DescribeType(text, type);
            }
        }

        private static void DescribeType(StringBuilder text, Type type)
        {
            text.AppendLine();
            text.AppendLine("== " + type.FullName + " : " + (type.BaseType != null ? type.BaseType.Name : "-"));
            foreach (FieldInfo field in type.GetFields(Declared))
                text.AppendLine("  field " + (field.IsStatic ? "static " : "") + field.FieldType.Name + " " + field.Name);
            foreach (PropertyInfo property in type.GetProperties(Declared))
            {
                string access = (property.CanRead ? " get" : "") + (property.CanWrite ? " set" : "");
                text.AppendLine("  prop " + property.PropertyType.Name + " " + property.Name + access);
            }
            foreach (MethodInfo method in type.GetMethods(Declared))
            {
                if (!method.IsSpecialName) text.AppendLine("  method " + Signature(method));
            }
        }

        private static string Signature(MethodInfo method)
        {
            List<string> parameters = new List<string>();
            foreach (ParameterInfo parameter in method.GetParameters()) parameters.Add(parameter.ParameterType.Name + " " + parameter.Name);
            string start = (method.IsStatic ? "static " : "") + method.ReturnType.Name + " " + method.Name;
            return start + "(" + string.Join(", ", parameters.ToArray()) + ")";
        }
    }
}
#endif
