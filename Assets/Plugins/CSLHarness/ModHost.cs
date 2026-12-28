#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using ICities;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Loads one mod and does with it what the game does: switches it on, makes its options page, and tells it that a city is loaded.
    /// </summary>
    public class ModHost
    {
        /// <summary>The hosts of all mods that are loaded, which look for each other's libraries.</summary>
        private static readonly List<ModHost> all = new List<ModHost>();

        private readonly UIEnvironment env;
        private readonly Dictionary<string, Assembly> loadedByName = new Dictionary<string, Assembly>();
        private readonly List<ILoadingExtension> extensions = new List<ILoadingExtension>();
        private readonly List<ISerializableDataExtension> dataExtensions = new List<ISerializableDataExtension>();

        private Assembly assembly;
        private IUserMod userMod;
        private string modFolder;
        private PluginManager.PluginInfo plugin;
        private UIPanel settingsWindow;
        private bool levelLoaded;
        private LoadMode lastMode = LoadMode.NewGame;

        public ModHost(UIEnvironment env)
        {
            this.env = env;
        }

        /// <summary>Whether <see cref="ShowSettings"/> uses the game's own UIHelper instead of the simple controls of the harness.</summary>
        public bool UseGameHelper { get; set; }

        public string CurrentPath { get; private set; }

        public bool IsLoaded { get { return assembly != null; } }

        public string ModName
        {
            get
            {
                if (userMod == null) return null;
                try
                {
                    return userMod.Name;
                }
                catch (Exception)
                {
                    return "(Name threw)";
                }
            }
        }

        // ------------------------------------------------------------------ load

        public bool Load(string path)
        {
            Unload();
            GameForMods.Loading();      // makes the tool controller, which the game has before any mod asks for the load mode

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                HarnessLog.Add("File not found: " + path);
                return false;
            }

            try
            {
                CurrentPath = path;
                modFolder = ModFiles.Install(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path));
                loadedByName.Clear();
                plugin = null;
                HelpToFindLibraries();

                assembly = Assembly.Load(GameAssemblies.ReadForLoading(path));
                loadedByName[assembly.GetName().Name] = assembly;
                LogMissingReferences();
                CreateUserMod();
                AddNeededMods();
                LogName(path);
                return true;
            }
            catch (Exception e)
            {
                HarnessLog.Add("Load failed: " + e);
                assembly = null;
                userMod = null;
                return false;
            }
        }

        public bool Reload()
        {
            bool wantSettings = settingsWindow != null;
            bool wantLevel = levelLoaded;
            LoadMode mode = lastMode;

            if (!Load(CurrentPath)) return false;
            if (wantLevel) SimulateLevelLoaded(mode);
            if (wantSettings) ShowSettings();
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

        private static Type FindUserMod(Assembly assembly)
        {
            foreach (Type type in Members.TypesInMod(assembly))
            {
                if (Members.IsConcrete(type) && typeof(IUserMod).IsAssignableFrom(type)) return type;
            }
            return null;
        }

        private void CreateUserMod()
        {
            Type type = FindUserMod(assembly);
            if (type == null) return;
            AddToModList();     // before the mod is created, as in the game: it may look itself up at once
            userMod = (IUserMod)Activator.CreateInstance(type);
            if (plugin != null) ModList.SetInstance(plugin, userMod);
        }

        private void AddToModList()
        {
            try
            {
                PluginManager.PluginInfo entry = ModList.Create(modFolder, assembly);
                ModList.Add(entry);
                plugin = entry;
                foreach (Assembly library in loadedByName.Values)
                {
                    if (File.Exists(FileInMod(library.GetName().Name))) AddToOwnPlugin(library);
                }
                ModList.AddHarmony(modFolder);
            }
            catch (Exception e)
            {
                HarnessLog.Add("The mod is not in the list of mods: " + e);
                plugin = null;
            }
        }

        /// <summary>
        /// When the mod uses another mod that is installed on this computer, that one is in the list of mods too, as in the game.
        /// It is there for the mod, but it is not started.
        /// </summary>
        private void AddNeededMods()
        {
            foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
            {
                try
                {
                    AddNeededMod(reference);
                }
                catch (Exception e)
                {
                    HarnessLog.Add("The other mod " + reference.Name + " could not be added: " + e);
                }
            }
        }

        private void AddNeededMod(AssemblyName reference)
        {
            string name = reference.Name;
            bool isHarmony = name.IndexOf("Harmony", StringComparison.Ordinal) >= 0;
            if (isHarmony || File.Exists(Path.Combine(GameAssemblies.ManagedPath, name + ".dll"))) return;

            // A library that the mod brings along is taken from its own folder, and belongs to it.
            if (File.Exists(FileInMod(name)))
            {
                Assembly.Load(reference);
                return;
            }

            string file = ModFiles.Find(name);
            if (file == null) return;
            Assembly other;
            if (!loadedByName.TryGetValue(name, out other))
            {
                other = Assembly.Load(GameAssemblies.ReadForLoading(file));
                loadedByName[name] = other;
            }

            Type otherMod = FindUserMod(other);
            if (otherMod == null)
            {
                // A library that several mods bring along: it asks the list which mod it belongs to.
                AddToOwnPlugin(other);
                return;
            }

            PluginManager.PluginInfo entry = ModList.Create(Path.GetDirectoryName(file), other);
            ModList.SetInstance(entry, Activator.CreateInstance(otherMod));
            ModList.Add(entry);
            HarnessLog.Add("The mod uses another mod, which is there too: " + name + " (" + file + ")");
        }

        private void AddToOwnPlugin(Assembly library)
        {
            if (plugin != null && !plugin.ContainsAssembly(library)) plugin.AddAssembly(library);
        }

        private string FileInMod(string assemblyName)
        {
            return Path.Combine(modFolder, assemblyName + ".dll");
        }

        private void LogName(string path)
        {
            if (userMod == null)
            {
                HarnessLog.Add("Loaded " + Path.GetFileName(path) + " but found no IUserMod implementation.");
                return;
            }
            try
            {
                HarnessLog.Add("Loaded mod: " + userMod.Name + " - " + userMod.Description);
            }
            catch (Exception e)
            {
                HarnessLog.Add("The mod's name or description threw: " + e);
            }
        }

        // ------------------------------------------------------------------ libraries

        private void HelpToFindLibraries()
        {
            AppDomain.CurrentDomain.AssemblyResolve -= OnResolve;
            AppDomain.CurrentDomain.AssemblyResolve += OnResolve;
            all.Remove(this);
            all.Add(this);
        }

        private void LogMissingReferences()
        {
            try
            {
                AssemblyName[] references = assembly.GetReferencedAssemblies();
                HarnessLog.Add("Auditing " + references.Length + " referenced assembly/assemblies for " + assembly.GetName().Name + ".");
                foreach (AssemblyName reference in references)
                {
                    if (loadedByName.ContainsKey(reference.Name) || File.Exists(FileInMod(reference.Name))) continue;
                    if (GameAssemblies.Resolve(reference.Name) != null) continue;
                    HarnessLog.Add("Missing mod reference: " + reference.FullName);
                    HarnessLog.Add("  Expected beside mod DLL: " + FileInMod(reference.Name));
                    HarnessLog.Add("  Also checked the game's Managed folder.");
                }
            }
            catch (Exception e)
            {
                HarnessLog.Add("Reference audit failed: " + e);
            }
        }

        private Assembly OnResolve(object sender, ResolveEventArgs args)
        {
            if (modFolder == null) return null;
            try
            {
                return FindLibrary(new AssemblyName(args.Name).Name, args.Name);
            }
            catch (Exception e)
            {
                HarnessLog.Add("Assembly resolve failed for " + args.Name + ": " + e);
                return null;
            }
        }

        /// <summary>Looks in the mod's folder, then in the game, then in the folders of the other loaded mods, then in all installed mods.</summary>
        private Assembly FindLibrary(string name, string fullName)
        {
            if (HarmonyApi.IsHarmony(name)) return typeof(HarmonyLib.Harmony).Assembly;

            Assembly found;
            if (loadedByName.TryGetValue(name, out found)) return found;

            if (File.Exists(FileInMod(name)))
            {
                found = LoadLibrary(name, FileInMod(name));
                HarnessLog.Add("Loaded mod dependency: " + name);
                return found;
            }

            found = GameAssemblies.Resolve(name);
            if (found != null) return found;

            foreach (ModHost host in all)
            {
                bool hasIt = host != this && host.modFolder != null && File.Exists(host.FileInMod(name));
                if (hasIt) return host.FindLibrary(name, fullName);
            }

            string installed = ModFiles.Find(name);
            if (installed != null)
            {
                found = Assembly.Load(GameAssemblies.ReadForLoading(installed));
                loadedByName[name] = found;
                HarmonyApi.OnLoaded(name, found);
                return found;
            }

            HarnessLog.Add("Assembly resolve failed: " + fullName);
            HarnessLog.Add("  Looked for: " + FileInMod(name));
            HarnessLog.Add("  Also checked the game's Managed folder.");
            return null;
        }

        /// <summary>As in the game, all the DLLs in the mod's folder belong to it: libraries look themselves up in the list of mods.</summary>
        private Assembly LoadLibrary(string name, string file)
        {
            Assembly library = Assembly.Load(GameAssemblies.ReadForLoading(file));
            loadedByName[name] = library;
            AddToOwnPlugin(library);
            HarmonyApi.OnLoaded(name, library);
            return library;
        }

        // ------------------------------------------------------------------ options page

        private MethodInfo SettingsMethod
        {
            get { return userMod.GetType().GetMethod("OnSettingsUI", new Type[] { typeof(UIHelperBase) }); }
        }

        /// <summary>Opens the mod's options page in a window.</summary>
        public void ShowSettings()
        {
            if (userMod == null)
            {
                HarnessLog.Add("No IUserMod loaded.");
                return;
            }

            HideSettings();
            if (SettingsMethod == null)
            {
                HarnessLog.Add(userMod.GetType().Name + " has no OnSettingsUI(UIHelperBase).");
                return;
            }

            UIPanel content;
            settingsWindow = env.CreateWindow("Options: " + ModName, new Vector2(640f, 720f), out content);
            try
            {
                object helper = UseGameHelper ? CreateGameHelper(content) : null;
                if (helper == null) helper = CreateHarnessHelper(content);
                SettingsMethod.Invoke(userMod, new object[] { helper });
                HarnessLog.Add("OnSettingsUI built.");
            }
            catch (Exception e)
            {
                HarnessLog.Add("OnSettingsUI threw: " + e);
            }
        }

        public void HideSettings()
        {
            if (settingsWindow != null) UnityEngine.Object.Destroy(settingsWindow.gameObject);
            settingsWindow = null;
        }

        private object CreateHarnessHelper(UIPanel content)
        {
            Type type = typeof(UIHelperBase);
            return UIHelperProxy.Create(type, new HelperDispatcher(env, content, type, content.width));
        }

        private static object CreateGameHelper(UIPanel content)
        {
            Type type = GameAssemblies.FindType("UIHelper");
            if (type == null)
            {
                HarnessLog.Add("Game UIHelper not available; using the harness helper.");
                return null;
            }
            HarnessLog.Add("Game UIHelper found: " + type.FullName + " in " + type.Assembly.GetName().Name);
            return Activator.CreateInstance(type, new object[] { content });
        }

        /// <summary>
        /// The game makes the mod's options page while it starts, also when nobody opens it. Mods load their texts there.
        /// It stays invisible here.
        /// </summary>
        public void MakeSettings()
        {
            if (userMod == null || SettingsMethod == null) return;
            try
            {
                UIScrollablePanel page = (UIScrollablePanel)env.View.AddUIComponent(typeof(UIScrollablePanel));
                page.name = "Options of the mod";
                page.size = new Vector2(744f, 700f);
                page.relativePosition = new Vector3(0f, -2000f);
                page.autoLayout = true;
                page.autoLayoutDirection = LayoutDirection.Vertical;
                page.opacity = 0f;
                page.isInteractive = false;
                object helper = Activator.CreateInstance(GameAssemblies.FindType("UIHelper"), new object[] { page });
                SettingsMethod.Invoke(userMod, new object[] { helper });
                page.isVisible = false;
            }
            catch (Exception e)
            {
                HarnessLog.Add("The mod's options page was not made: " + (e.InnerException ?? e));
            }
        }

        // ------------------------------------------------------------------ what the game tells the mod

        /// <summary>What the game does when the mod is switched on in the content manager. Returns what went wrong, or null.</summary>
        public string Enable()
        {
            if (userMod == null) return null;
            MethodInfo method = userMod.GetType().GetMethod("OnEnabled", Members.OfObject, null, Type.EmptyTypes, null);
            if (method == null) return null;
            try
            {
                method.Invoke(userMod, null);
                return null;
            }
            catch (Exception e)
            {
                return "The mod's OnEnabled threw: " + (e.InnerException ?? e);
            }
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
            CreateLoadingExtensions();
            // As in the game, what the mod keeps in the save is read before it hears that the city is loaded.
            LoadSavedData();
            foreach (ILoadingExtension extension in extensions.ToArray())
            {
                Tell(extension, "OnLevelLoaded", delegate { extension.OnLevelLoaded(mode); });
            }
            levelLoaded = true;
            HarnessLog.Add("Simulated OnLevelLoaded(" + mode + ") on " + extensions.Count + " extension(s).");
        }

        public void SimulateLevelUnloading()
        {
            foreach (ILoadingExtension extension in extensions.ToArray())
            {
                Tell(extension, "OnLevelUnloading", extension.OnLevelUnloading);
                Tell(extension, "OnReleased", extension.OnReleased);
            }
            foreach (ISerializableDataExtension extension in dataExtensions.ToArray()) Tell(extension, "OnReleased", extension.OnReleased);
            dataExtensions.Clear();
            extensions.Clear();
            levelLoaded = false;
            HarnessLog.Add("Simulated OnLevelUnloading / OnReleased.");
        }

        private void CreateLoadingExtensions()
        {
            foreach (Type type in Members.TypesInMod(assembly))
            {
                if (!Members.IsConcrete(type) || !typeof(ILoadingExtension).IsAssignableFrom(type)) continue;
                try
                {
                    // As in the game, a mod class that is an extension too is not created twice.
                    bool isUserMod = userMod != null && userMod.GetType() == type;
                    ILoadingExtension extension = (ILoadingExtension)(isUserMod ? userMod : Activator.CreateInstance(type));
                    extensions.Add(extension);
                    extension.OnCreated(GameForMods.Loading());
                }
                catch (Exception e)
                {
                    HarnessLog.Add(type.Name + ".OnCreated threw: " + e);
                }
            }
        }

        private void LoadSavedData()
        {
            ISerializableData data = GameForMods.SavedData();
            if (data == null) return;
            foreach (Type type in Members.TypesInMod(assembly))
            {
                if (!Members.IsConcrete(type) || !typeof(ISerializableDataExtension).IsAssignableFrom(type)) continue;
                try
                {
                    ISerializableDataExtension extension = (ISerializableDataExtension)Activator.CreateInstance(type);
                    dataExtensions.Add(extension);
                    extension.OnCreated(data);
                    extension.OnLoadData();
                }
                catch (Exception e)
                {
                    HarnessLog.Add(type.Name + ".OnLoadData threw: " + e);
                }
            }
        }

        private delegate void Message();

        private static void Tell(object extension, string name, Message message)
        {
            try
            {
                message();
            }
            catch (Exception e)
            {
                HarnessLog.Add(extension.GetType().Name + "." + name + " threw: " + e);
            }
        }
    }
}
#endif
