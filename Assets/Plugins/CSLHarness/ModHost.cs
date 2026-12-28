#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework.PlatformServices;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using ICities;
using UnityEngine;

namespace CSLHarness
{
    public class ModHost
    {
        private readonly UIEnvironment env;
        private readonly Dictionary<string, Assembly> loadedByName = new Dictionary<string, Assembly>();
        private readonly List<ILoadingExtension> extensions = new List<ILoadingExtension>();
        private readonly List<ISerializableDataExtension> dataExtensions = new List<ISerializableDataExtension>();

        private Assembly assembly;
        private IUserMod userMod;
        private string currentPath;
        private string modDir;
        private PluginManager.PluginInfo ownPlugin;
        private static readonly List<ModHost> resolving = new List<ModHost>();
        private UIPanel settingsPanel;
        private bool levelLoaded;
        private LoadMode lastMode = LoadMode.NewGame;

        public ModHost(UIEnvironment env)
        {
            this.env = env;
        }

        public bool UseGameHelper;

        public bool IsLoaded 
        { 
            get 
            { 
                return assembly != null; 
            } 
        }

        public bool LevelLoaded 
        { 
            get 
            { 
                return levelLoaded; 
            } 
        }

        public string CurrentPath 
        { 
            get 
            { 
                return currentPath; 
            } 
        }


        public string ModName
        {
            get
            {
                if (userMod == null) 
                { 
                    return null; 
                }

                try { return userMod.Name; }
                catch (Exception) { return "(Name threw)"; }
            }
        }

        public bool Load(string path)
        {
            Unload();
            LoadingForMods();      // makes the tool controller the game has before any mod asks for the load mode

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                HarnessLog.Add("File not found: " + path);
                return false;
            }

            try
            {
                currentPath = path;
                modDir = Install(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path));
                loadedByName.Clear();
                ownPlugin = null;

                AppDomain.CurrentDomain.AssemblyResolve -= OnResolve;
                AppDomain.CurrentDomain.AssemblyResolve += OnResolve;
                resolving.Remove(this); resolving.Add(this);

                assembly = Assembly.Load(GameAssemblies.ReadForLoading(path));
                loadedByName[assembly.GetName().Name] = assembly;

                AuditReferences(assembly);

                foreach (Type t in SafeTypes(assembly))
                {
                    if (!IsConcrete(t) || !typeof(IUserMod).IsAssignableFrom(t))
                    {
                        continue;
                    }

                    PluginManager.PluginInfo plugin = RegisterPlugin();
                    userMod = (IUserMod)Activator.CreateInstance(t);
                    if (plugin != null)
                    {
                        SetPluginField(plugin, "m_UserModInstance", userMod);
                        SetPluginField(plugin, "m_error", Enum.ToObject(typeof(PluginManager.PluginInfo).GetField("m_error", BindingFlags.Instance | BindingFlags.NonPublic).FieldType, 0));    // made, no error
                    }
                    break;
                }
                AddNeededMods(assembly);

                if (userMod == null)
                {
                    HarnessLog.Add("Loaded " + Path.GetFileName(path) + " but found no IUserMod implementation.");
                }
                else
                {
                    try { HarnessLog.Add("Loaded mod: " + userMod.Name + " - " + userMod.Description); }
                    catch (Exception e) { HarnessLog.Add("The mod's name or description threw: " + Describe(e)); }
                }

                return true;
            }
            catch (Exception e)
            {
                HarnessLog.Add("Load failed: " + Describe(e));
                assembly = null;
                userMod = null;
                return false;
            }
        }

        /// <summary>Puts the mod where the game has local mods: Addons/Mods/name in the folder for settings, which is the tool's own one here. Some mods look for their files there.</summary>
        private static string Install(string from, string name)
        {
            try
            {
                string to = Path.Combine(Path.Combine(Path.Combine(ColossalFramework.IO.DataLocation.localApplicationData, "Addons"), "Mods"), name);
                if (Path.GetFullPath(to).StartsWith(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), StringComparison.OrdinalIgnoreCase) == false) return from;      // never the player's real folder
                foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
                {
                    string copy = Path.Combine(to, file.Substring(from.Length).TrimStart('\\', '/'));
                    if (File.Exists(copy) && File.GetLastWriteTimeUtc(copy) == File.GetLastWriteTimeUtc(file)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    File.Copy(file, copy, true);
                }
                return to;
            }
            catch (Exception e)
            {
                HarnessLog.Add("The mod stays in its build folder: " + e.Message);
                return from;
            }
        }

        /// <summary>Many mods look themselves up in the game's list of mods, for example to find their translation files.</summary>
        private PluginManager.PluginInfo RegisterPlugin()
        {
            try
            {
                PluginManager.userModType = typeof(IUserMod);
                FieldInfo list = typeof(PluginManager).GetField("m_Plugins", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                Dictionary<string, PluginManager.PluginInfo> plugins = (Dictionary<string, PluginManager.PluginInfo>)list.GetValue(PluginManager.instance);
                if (plugins == null) list.SetValue(PluginManager.instance, plugins = new Dictionary<string, PluginManager.PluginInfo>());
                PluginManager.PluginInfo plugin = new PluginManager.PluginInfo(modDir, false, PublishedFileId.invalid);
                SetPluginField(plugin, "m_Assemblies", new List<Assembly> { assembly });
                SetPluginField(plugin, "m_OverrideState", PluginManager.OverrideState.Enabled);
                // other mods that are loaded next to this one stay in the list
                plugins[modDir] = plugin;
                ownPlugin = plugin;
                foreach (Assembly library in loadedByName.Values)
                {
                    if (File.Exists(Path.Combine(modDir, library.GetName().Name + ".dll")) && !plugin.ContainsAssembly(library)) plugin.AddAssembly(library);
                }

                // In the game the Harmony mod is always one of the enabled mods, and mods look for it in the list.
                string harmonyDir = Path.Combine(Path.GetDirectoryName(modDir.TrimEnd(Path.DirectorySeparatorChar, '/')) ?? modDir, "2040656402");
                if (!plugins.ContainsKey(harmonyDir))
                {
                    PluginManager.PluginInfo harmony = new PluginManager.PluginInfo(harmonyDir, false, PublishedFileId.invalid);
                    SetPluginField(harmony, "m_Assemblies", new List<Assembly> { typeof(HarmonyLib.Harmony).Assembly });
                    SetPluginField(harmony, "m_OverrideState", PluginManager.OverrideState.Enabled);
                    SetPluginField(harmony, "m_UserModInstance", new HarmonyStandIn());
                    SetPluginField(harmony, "m_error", Enum.ToObject(typeof(PluginManager.PluginInfo).GetField("m_error", BindingFlags.Instance | BindingFlags.NonPublic).FieldType, 0));
                    plugins[harmonyDir] = harmony;
                }
                return plugin;
            }
            catch (Exception e)
            {
                HarnessLog.Add("The mod is not in the list of mods: " + Describe(e));
                return null;
            }
        }

        /// <summary>When the mod uses another mod that is installed on this computer, that one is in the list of mods too, as in the game. It is there for the mod, but it is not started.</summary>
        private void AddNeededMods(Assembly mod)
        {
            foreach (AssemblyName reference in mod.GetReferencedAssemblies())
            {
                try
                {
                    if (reference.Name.IndexOf("Harmony", StringComparison.Ordinal) >= 0 || File.Exists(Path.Combine(GameAssemblies.ManagedPath ?? "", reference.Name + ".dll"))) continue;
                    // a library that the mod brings along is taken from its own folder, and belongs to it
                    if (File.Exists(Path.Combine(modDir, reference.Name + ".dll"))) { Assembly.Load(reference); continue; }
                    string file = FindMod(reference.Name);
                    if (file == null) continue;
                    Assembly other;
                    if (!loadedByName.TryGetValue(reference.Name, out other)) loadedByName[reference.Name] = other = Assembly.Load(GameAssemblies.ReadForLoading(file));
                    Type modType = null;
                    foreach (Type t in SafeTypes(other)) if (IsConcrete(t) && typeof(IUserMod).IsAssignableFrom(t)) modType = t;
                    if (modType == null)      // a library that several mods bring along: it asks the list which mod it belongs to
                    {
                        if (ownPlugin != null && !ownPlugin.ContainsAssembly(other)) ownPlugin.AddAssembly(other);
                        continue;
                    }
                    PluginManager.PluginInfo plugin = new PluginManager.PluginInfo(Path.GetDirectoryName(file), false, PublishedFileId.invalid);
                    SetPluginField(plugin, "m_Assemblies", new List<Assembly> { other });
                    SetPluginField(plugin, "m_OverrideState", PluginManager.OverrideState.Enabled);
                    SetPluginField(plugin, "m_UserModInstance", Activator.CreateInstance(modType));
                    SetPluginField(plugin, "m_error", Enum.ToObject(typeof(PluginManager.PluginInfo).GetField("m_error", BindingFlags.Instance | BindingFlags.NonPublic).FieldType, 0));
                    ((Dictionary<string, PluginManager.PluginInfo>)typeof(PluginManager).GetField("m_Plugins", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(PluginManager.instance))[plugin.modPath] = plugin;
                    HarnessLog.Add("The mod uses another mod, which is there too: " + reference.Name + " (" + file + ")");
                }
                catch (Exception e) { HarnessLog.Add("The other mod " + reference.Name + " could not be added: " + Describe(e)); }
            }
        }

        /// <summary>A mod's file in the player's own mods or in the ones from the Workshop. It is only read.</summary>
        private static string FindMod(string name)
        {
            string own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Colossal Order/Cities_Skylines/Addons/Mods");
            string shop = string.IsNullOrEmpty(GameAssemblies.ManagedPath) ? null : Path.GetFullPath(Path.Combine(GameAssemblies.ManagedPath, "../../../../workshop/content/255710"));
            foreach (string place in new string[] { own, shop })
            {
                if (place == null || !Directory.Exists(place)) continue;
                foreach (string folder in Directory.GetDirectories(place))
                {
                    string file = Path.Combine(folder, name + ".dll");
                    if (File.Exists(file)) return file;
                }
            }
            return null;
        }

        private static void SetPluginField(PluginManager.PluginInfo plugin, string name, object value)
        {
            typeof(PluginManager.PluginInfo).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(plugin, value);
        }

        public bool Reload()
        {
            string path = currentPath;
            bool wantSettings = settingsPanel != null;
            bool wantLevel = levelLoaded;
            LoadMode mode = lastMode;

            if (!Load(path)) 
            { 
                return false; 
            }

            if (wantLevel) 
            { 
                SimulateLevelLoaded(mode); 
            }

            if (wantSettings) 
            { 
                ShowSettings(); 
            }

            return true;
        }

        public void Unload()
        {
            if (levelLoaded) SimulateLevelUnloading();

            HideSettings();
            env.ClearUI();
            extensions.Clear();
            userMod = null;
            assembly = null;
        }

        void AuditReferences(Assembly mainAssembly)
        {
            try
            {
                AssemblyName[] references = mainAssembly.GetReferencedAssemblies();

                HarnessLog.Add("Auditing " + references.Length + " referenced assembly/assemblies for " + mainAssembly.GetName().Name + ".");

                foreach (AssemblyName reference in references)
                {
                    string simpleName = reference.Name;

                    if (loadedByName.ContainsKey(simpleName))
                    { 
                        continue; 
                    }

                    string candidate = Path.Combine(modDir, simpleName + ".dll");

                    if (File.Exists(candidate))
                    {
                        continue;
                    }

                    Assembly gameAssembly = GameAssemblies.Resolve(simpleName);

                    if (gameAssembly == null)
                    {
                        HarnessLog.Add("Missing mod reference: " + reference.FullName);
                        HarnessLog.Add("  Expected beside mod DLL: " + candidate);
                        HarnessLog.Add("  Also checked the game's Managed folder.");
                    }
                }
            }
            catch (Exception e)
            {
                HarnessLog.Add("Reference audit failed: " + Describe(e));
            }
        }

        Assembly OnResolve(object sender, ResolveEventArgs args)
        {
            if (modDir == null) return null;

            try
            {
                string name = new AssemblyName(args.Name).Name;
                Assembly found;

                // The harness has the same Harmony as the game (the one of the CitiesHarmony mod). Mods may ask for it under either name.
                if (name == "CitiesHarmony.Harmony" || name == "0Harmony") return typeof(HarmonyLib.Harmony).Assembly;

                if (loadedByName.TryGetValue(name, out found))
                { 
                    return found; 
                }

                string candidate = Path.Combine(modDir, name + ".dll");

                if (!File.Exists(candidate))
                {
                    Assembly gameAssembly = GameAssemblies.Resolve(name);
                    // asked by a mod that is loaded next to this one: that one has it in its own folder
                    if (gameAssembly == null) foreach (ModHost host in resolving) if (host != this && host.modDir != null && File.Exists(Path.Combine(host.modDir, name + ".dll"))) return host.OnResolve(sender, args);
                    string other = gameAssembly == null ? FindMod(name) : null;
                    if (other != null)
                    {
                        loadedByName[name] = Assembly.Load(GameAssemblies.ReadForLoading(other));
                        if (name == "CitiesHarmony.API") HarmonyIsReady(loadedByName[name]);
                        return loadedByName[name];
                    }

                    if (gameAssembly == null)
                    {
                        HarnessLog.Add("Assembly resolve failed: " + args.Name);
                        HarnessLog.Add("  Looked for: " + candidate);
                        HarnessLog.Add("  Also checked the game's Managed folder.");
                    }

                    return gameAssembly;
                }

                found = Assembly.Load(GameAssemblies.ReadForLoading(candidate));
                loadedByName[name] = found;
                // as in the game, all the dlls in the mod's folder belong to it: libraries look themselves up in the list of mods
                if (ownPlugin != null && !ownPlugin.ContainsAssembly(found)) ownPlugin.AddAssembly(found);
                if (name == "CitiesHarmony.API") HarmonyIsReady(found);

                HarnessLog.Add("Loaded mod dependency: " + name);
                return found;
            }
            catch (Exception e)
            {
                HarnessLog.Add("Assembly resolve failed for " + args.Name + ": " + Describe(e));
                return null;
            }
        }

        /// <summary>Most mods ask through this small library whether the Harmony mod is there, and it asks Steam. Harmony is always ready here.</summary>
        private static readonly List<Assembly> harmonyReady = new List<Assembly>();

        private static void HarmonyIsReady(Assembly api)
        {
            if (harmonyReady.Contains(api)) return;
            harmonyReady.Add(api);
            Type helper = api.GetType("CitiesHarmony.API.HarmonyHelper");
            if (helper == null) return;
            BindingFlags all = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            HarmonyLib.Harmony harmony = new HarmonyLib.Harmony("CSLHarness.HarmonyReady");
            foreach (MethodInfo m in helper.GetMethods(all))
            {
                string prefix = m.Name == "DoOnHarmonyReady" ? "DoItNow" : m.Name == "get_IsHarmonyInstalled" ? "Installed" : m.Name == "EnsureHarmonyInstalled" ? "Nothing" : null;
                if (prefix != null) harmony.Patch(m, new HarmonyLib.HarmonyMethod(typeof(ModHost).GetMethod(prefix, all)));
            }
        }

        private static bool DoItNow(object[] __args) { ((Delegate)__args[0]).DynamicInvoke(); return false; }
        private static bool Installed(ref bool __result) { __result = true; return false; }
        private static bool Nothing() { return false; }

        public void ShowSettings()
        {
            if (userMod == null)
            {
                HarnessLog.Add("No IUserMod loaded.");
                return;
            }

            HideSettings();

            MethodInfo method = userMod.GetType().GetMethod("OnSettingsUI", new Type[] { typeof(UIHelperBase) });

            if (method == null)
            {
                HarnessLog.Add(userMod.GetType().Name + " has no OnSettingsUI(UIHelperBase).");
                return;
            }

            UIPanel content;
            settingsPanel = env.CreateWindow("Options: " + ModName, new Vector2(640f, 720f), out content);

            try
            {
                Type helperType = typeof(UIHelperBase);
                object helper = null;

                if (UseGameHelper)
                {
                    Type gameHelper = GameAssemblies.FindType("UIHelper") ?? GameAssemblies.FindType("ColossalFramework.UI.UIHelper");
                    if (gameHelper == null)
                    {
                        Assembly gameAssembly = GameAssemblies.Resolve("Assembly-CSharp");

                        if (gameAssembly != null)
                        {
                            foreach (Type candidate in SafeTypes(gameAssembly))
                            {
                                if (candidate.Name == "UIHelper" && !candidate.IsAbstract && typeof(UIHelperBase).IsAssignableFrom(candidate))
                                {
                                    gameHelper = candidate;
                                    break;
                                }
                            }
                        }
                    }

                    if (gameHelper != null)
                    {
                        HarnessLog.Add("Game UIHelper found: " + gameHelper.FullName + " in " + gameHelper.Assembly.GetName().Name);
                    }

                    if (gameHelper != null)
                    { 
                        helper = Activator.CreateInstance(gameHelper, new object[] { content }); 
                    }
                    else
                    { 
                        HarnessLog.Add("Game UIHelper not available; using the harness helper."); 
                    }
                }

                if (helper == null)
                {
                    helper = UIHelperProxy.Create(helperType, new HelperDispatcher(env, content, helperType, content.width));
                }

                method.Invoke(userMod, new object[] { helper });
                HarnessLog.Add("OnSettingsUI built.");
            }
            catch (Exception e)
            {
                HarnessLog.Add("OnSettingsUI threw: " + Describe(e));
            }
        }

        /// <summary>The game makes the mod's options page while it starts, also when nobody opens it. Mods load their texts there. It stays invisible here.</summary>
        public void MakeSettings()
        {
            MethodInfo method = userMod == null ? null : userMod.GetType().GetMethod("OnSettingsUI", new Type[] { typeof(UIHelperBase) });
            if (method == null) return;
            try
            {
                UIScrollablePanel page = (UIScrollablePanel)env.View.AddUIComponent(typeof(UIScrollablePanel));
                page.name = "Options of the mod"; page.size = new Vector2(744f, 700f); page.relativePosition = new Vector3(0f, -2000f);
                page.autoLayout = true; page.autoLayoutDirection = LayoutDirection.Vertical; page.opacity = 0f; page.isInteractive = false;
                Assembly game = GameAssemblies.Resolve("Assembly-CSharp");
                method.Invoke(userMod, new object[] { Activator.CreateInstance(game.GetType("UIHelper"), new object[] { page }) });
                page.isVisible = false;
            }
            catch (Exception e) { HarnessLog.Add("The mod's options page was not made: " + Describe(e.InnerException ?? e)); }
        }

        public void HideSettings()
        {
            if (settingsPanel != null)
            { 
                UnityEngine.Object.Destroy(settingsPanel.gameObject); 
            }

            settingsPanel = null;
        }

        /// <summary>What the game does when the mod is switched on in the content manager. Returns what went wrong, or null.</summary>
        public string Enable()
        {
            if (userMod == null) return null;
            MethodInfo method = userMod.GetType().GetMethod("OnEnabled", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (method == null) return null;
            try { method.Invoke(userMod, null); return null; }
            catch (Exception e) { return "The mod's OnEnabled threw: " + (e.InnerException ?? e); }
        }

        /// <summary>What the game gives a mod when it is created: the loading object, which knows the load mode through the tool manager.</summary>
        private static ILoading LoadingForMods()
        {
            try
            {
                Assembly game = GameAssemblies.Resolve("Assembly-CSharp");
                Type singleton = typeof(ColossalFramework.Singleton<>);
                object tools = singleton.MakeGenericType(game.GetType("ToolManager")).GetProperty("instance").GetValue(null, null);
                FieldInfo properties = tools.GetType().GetField("m_properties");
                if (properties.GetValue(tools) == null)
                {
                    GameObject go = new GameObject("Tool Controller (stand-in)");
                    go.SetActive(false);
                    properties.SetValue(tools, go.AddComponent(game.GetType("ToolController")));
                }
                object loading = singleton.MakeGenericType(game.GetType("LoadingManager")).GetProperty("instance").GetValue(null, null);
                FieldInfo wrapper = loading.GetType().GetField("m_LoadingWrapper", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (wrapper == null) { HarnessLog.Add("The game's LoadingManager has no m_LoadingWrapper: mods get no loading object."); return null; }
                if (wrapper.GetValue(loading) == null)
                {
                    // The loading manager sleeps here, so it did not make this. Its constructor would create the mods' extensions a second time, so it is not run.
                    // Without this object many mods take it that no city is loaded, and switch their patches off again.
                    object made = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(wrapper.FieldType);
                    foreach (FieldInfo f in wrapper.FieldType.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
                        f.SetValue(made, f.FieldType.IsInstanceOfType(loading) ? loading : f.FieldType.IsGenericType ? Activator.CreateInstance(f.FieldType) : null);
                    wrapper.SetValue(loading, made);
                }
                return wrapper.GetValue(loading) as ILoading;
            }
            catch (Exception e) { HarnessLog.Add("No loading object for the mod: " + Describe(e)); return null; }
        }

        private static ISerializableData SavedDataForMods()
        {
            try
            {
                Type manager = GameAssemblies.Resolve("Assembly-CSharp").GetType("SimulationManager");
                object simulation = typeof(ColossalFramework.Singleton<>).MakeGenericType(manager).GetProperty("instance").GetValue(null, null);
                FieldInfo wrapper = manager.GetField("m_SerializableDataWrapper", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                return wrapper == null ? null : wrapper.GetValue(simulation) as ISerializableData;
            }
            catch (Exception e) { HarnessLog.Add("No saved data for the mod: " + Describe(e)); return null; }
        }

        public void SimulateLevelLoaded(LoadMode mode)
        {
            if (assembly == null)
            {
                HarnessLog.Add("Load a mod first.");
                return;
            }

            if (levelLoaded) SimulateLevelUnloading();

            lastMode = mode;

            foreach (Type t in SafeTypes(assembly))
            {
                if (!IsConcrete(t) || !typeof(ILoadingExtension).IsAssignableFrom(t)) 
                { 
                    continue; 
                }

                try
                {
                    ILoadingExtension ext = (ILoadingExtension)(userMod != null && userMod.GetType() == t ? userMod : Activator.CreateInstance(t));     // as in the game
                    extensions.Add(ext);
                    ext.OnCreated(LoadingForMods());
                }
                catch (Exception e)
                {
                    HarnessLog.Add(t.Name + ".OnCreated threw: " + Describe(e));
                }
            }

            // as in the game, what the mod keeps in the save is read before it hears that the city is loaded (here there is nothing saved)
            ISerializableData data = SavedDataForMods();
            foreach (Type t in SafeTypes(assembly))
            {
                if (data == null || !IsConcrete(t) || !typeof(ISerializableDataExtension).IsAssignableFrom(t)) continue;
                try
                {
                    ISerializableDataExtension ext = (ISerializableDataExtension)Activator.CreateInstance(t);
                    dataExtensions.Add(ext);
                    ext.OnCreated(data);
                    ext.OnLoadData();
                }
                catch (Exception e) { HarnessLog.Add(t.Name + ".OnLoadData threw: " + Describe(e)); }
            }

            foreach (ILoadingExtension ext in extensions.ToArray())
            {
                try 
                { 
                    ext.OnLevelLoaded(mode); 
                }
                catch (Exception e) 
                { 
                    HarnessLog.Add(ext.GetType().Name + ".OnLevelLoaded threw: " + Describe(e)); 
                }
            }

            levelLoaded = true;
            HarnessLog.Add("Simulated OnLevelLoaded(" + mode + ") on " + extensions.Count + " extension(s).");
        }

        public void SimulateLevelUnloading()
        {
            foreach (ILoadingExtension ext in extensions.ToArray())
            {
                try 
                { 
                    ext.OnLevelUnloading(); 
                }
                catch (Exception e) 
                { 
                    HarnessLog.Add(ext.GetType().Name + ".OnLevelUnloading threw: " + Describe(e)); 
                }

                try 
                { 
                    ext.OnReleased(); 
                }
                catch (Exception e) 
                { 
                    HarnessLog.Add(ext.GetType().Name + ".OnReleased threw: " + Describe(e)); 
                }
            }

            foreach (ISerializableDataExtension ext in dataExtensions.ToArray()) try { ext.OnReleased(); } catch (Exception e) { HarnessLog.Add(ext.GetType().Name + ".OnReleased threw: " + Describe(e)); }
            dataExtensions.Clear();
            extensions.Clear();
            levelLoaded = false;
            HarnessLog.Add("Simulated OnLevelUnloading / OnReleased.");
        }

        static bool IsConcrete(Type t)
        {
            return t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition && t.GetConstructor(Type.EmptyTypes) != null;
        }

        static Type[] SafeTypes(Assembly a)
        {
            try
            {
                return a.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                HarnessLog.Add("Assembly type scan had " + e.LoaderExceptions.Length + " loader exception(s).");

                for (int i = 0; i < e.LoaderExceptions.Length; i++)
                {
                    Exception inner = e.LoaderExceptions[i];

                    if (inner == null) 
                    { 
                        continue; 
                    }

                    HarnessLog.Add("Type load [" + i + "]: " + inner.GetType().Name + ": " + inner.Message);

                    if (inner.InnerException != null)
                    {
                        HarnessLog.Add("  Inner exception: " + inner.InnerException.GetType().Name + ": " + inner.InnerException.Message);

                        if (!string.IsNullOrEmpty(inner.InnerException.StackTrace))
                        { 
                            HarnessLog.Add("  Inner stack: " + inner.InnerException.StackTrace); 
                        }
                    }

                    if (!string.IsNullOrEmpty(inner.StackTrace))
                    { 
                        HarnessLog.Add("  Stack: " + inner.StackTrace); 
                    }
                }

                return Array.FindAll(e.Types, delegate(Type t) { return t != null; });
            }
        }

        static string Describe(Exception e)
        {
            return e == null ? "(null exception)" : e.ToString();
        }
    }

    /// <summary>More mods next to the first one, each in a host of its own: the game runs all mods that are switched on in the same session.</summary>
    /// <summary>Stands for the Harmony mod in the list of mods, which the game always has.</summary>
    public class HarmonyStandIn : IUserMod
    {
        public string Name { get { return "Harmony"; } }
        public string Description { get { return "Harmony"; } }
    }

    public class ExtraMods
    {
        private readonly List<ModHost> hosts = new List<ModHost>();

        /// <summary>Paths of the mods, separated by |. Returns what went wrong, or null.</summary>
        public string Load(UIEnvironment env, string paths)
        {
            if (string.IsNullOrEmpty(paths)) return null;
            string problem = null;
            foreach (string path in paths.Split('|'))
            {
                if (path.Length == 0) continue;
                ModHost host = new ModHost(env);
                if (host.Load(path)) hosts.Add(host);
                else problem = (problem == null ? "" : problem + "\n") + "A mod did not load: " + path;
            }
            return problem;
        }

        public string Enable()
        {
            string problem = null;
            foreach (ModHost host in hosts)
            {
                string one = host.Enable();
                if (one != null) problem = (problem == null ? "" : problem + "\n") + one;
            }
            return problem;
        }

        public void MakeSettings() { foreach (ModHost host in hosts) host.MakeSettings(); }

        public void SimulateLevelLoaded(LoadMode mode) { foreach (ModHost host in hosts) host.SimulateLevelLoaded(mode); }
    }
}
#endif
