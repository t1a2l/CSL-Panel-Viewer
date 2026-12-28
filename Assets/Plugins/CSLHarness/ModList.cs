#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework.PlatformServices;
using ColossalFramework.Plugins;
using ICities;

namespace CSLHarness
{
    /// <summary>The game's list of mods. Many mods look themselves up in it, for example to find their translation files.</summary>
    public static class ModList
    {
        private const string HarmonyWorkshopId = "2040656402";

        private static Dictionary<string, PluginManager.PluginInfo> Plugins
        {
            get
            {
                FieldInfo field = Members.Field(typeof(PluginManager), "m_Plugins");
                object plugins = field.GetValue(PluginManager.instance);
                if (plugins == null)
                {
                    plugins = new Dictionary<string, PluginManager.PluginInfo>();
                    field.SetValue(PluginManager.instance, plugins);
                }
                return (Dictionary<string, PluginManager.PluginInfo>)plugins;
            }
        }

        /// <summary>Makes the entry of a mod that is switched on. It is not in the list yet.</summary>
        public static PluginManager.PluginInfo Create(string folder, Assembly assembly)
        {
            PluginManager.userModType = typeof(IUserMod);
            PluginManager.PluginInfo plugin = new PluginManager.PluginInfo(folder, false, PublishedFileId.invalid);
            Set(plugin, "m_Assemblies", new List<Assembly> { assembly });
            Set(plugin, "m_OverrideState", PluginManager.OverrideState.Enabled);
            return plugin;
        }

        public static void SetInstance(PluginManager.PluginInfo plugin, object userMod)
        {
            Set(plugin, "m_UserModInstance", userMod);
            Type errorType = Members.Field(typeof(PluginManager.PluginInfo), "m_error").FieldType;
            object noError = Enum.ToObject(errorType, 0);
            Set(plugin, "m_error", noError);
        }

        public static void Add(PluginManager.PluginInfo plugin)
        {
            Plugins[plugin.modPath] = plugin;
        }

        /// <summary>In the game the Harmony mod is always one of the enabled mods, and mods look for it in the list.</summary>
        public static void AddHarmony(string folderOfAnyMod)
        {
            string mods = Path.GetDirectoryName(folderOfAnyMod.TrimEnd(Path.DirectorySeparatorChar, '/')) ?? folderOfAnyMod;
            string folder = Path.Combine(mods, HarmonyWorkshopId);
            if (Plugins.ContainsKey(folder)) return;
            PluginManager.PluginInfo harmony = Create(folder, typeof(HarmonyLib.Harmony).Assembly);
            SetInstance(harmony, new HarmonyStandIn());
            Add(harmony);
        }

        private static void Set(PluginManager.PluginInfo plugin, string field, object value)
        {
            Members.Field(typeof(PluginManager.PluginInfo), field).SetValue(plugin, value);
        }
    }

    /// <summary>Stands for the Harmony mod in the list of mods.</summary>
    public class HarmonyStandIn : IUserMod
    {
        public string Name { get { return "Harmony"; } }
        public string Description { get { return "Harmony"; } }
    }
}
#endif
