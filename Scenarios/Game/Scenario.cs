using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Opens any of the game's own panels, with its own script, in a fake city. args: "panel=CitizenWorldInfoPanel".
    /// "class=MyMod.MyPanel" opens a panel class of the mod in the same city.
    /// Panels about a building, person, vehicle and so on open on one of the samples in Shared/Samples.cs.</summary>
    public static partial class Scenario
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static T Unseen<T>(UIComponent parent) where T : UIComponent { var c = parent.AddUIComponent<T>(); c.size = Vector2.zero; c.opacity = 0f; return c; }

        static string Path(Component c, Transform top) { return c.transform == top || c.transform.parent == null ? c.name : c.name + "<" + c.transform.parent.name; }

        /// Texts that should have been replaced, such as "{0:N0}", "Template" and names of missing texts.
        static void Texts(UIComponent ui, string where, HashSet<string> seen)
        {
            foreach (var c in ui.GetComponentsInChildren<UITextComponent>())
                if (c.isVisible && c.text != null && System.Text.RegularExpressions.Regex.IsMatch(c.text, @"\{\d|Template|[Ll]orem|[A-Z]{3,}_[A-Z]{2,}|placeholder|123\.456|^Title$|^TITLE$|^Bandname|fgdf|\]:0|:0$|xxx|wanna|9001|NaN") && seen.Add(c.name + c.text))
                    Log("TEXT [" + where + "] " + Path(c, ui.transform) + " = " + c.text.Replace("\n", " "));
        }

        /// For tests: "call=Some.Type,Method,Method" calls methods of a mod's window (its static Instance) once the panel is open, as its keys would; "shot" is the picture of the whole window after that.
        static IEnumerator Later(Dictionary<string, string> args)
        {
            yield return new WaitForSeconds(4f);
            var names = args["call"].Split(',');
            foreach (var method in names.Skip(1))
            {
                try
                {
                    var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(names[0], false)).First(t => t != null);
                    type.GetMethod(method, All).Invoke(type.GetProperty("Instance", All).GetValue(null, null), null); Log("called " + method);
                }
                catch (Exception e) { Debug.LogException(e.InnerException ?? e); }
                yield return new WaitForSeconds(0.5f);
            }
            yield return new WaitForSeconds(1f); yield return new WaitForEndOfFrame();
            var picture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); picture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); picture.Apply();
            if (args.ContainsKey("shot")) System.IO.File.WriteAllBytes(args["shot"], picture.EncodeToPNG());
        }

        static partial void ModSteps(UIView view, Dictionary<string, string> args, Action level, ref IEnumerator steps);

        static MethodInfo modUpdateBindings;
        static bool ModUpdateBindings() { try { modUpdateBindings.Invoke(null, null); } catch (Exception e) { if (trace2Count++ < 2) Log("mod UpdateBindings failed: " + (e.InnerException ?? e)); } return false; }
        static int trace2Count;
        static Exception Trace2(Exception __exception) { if (__exception != null && trace2Count++ < 2) Log("trace2 " + __exception); return __exception; }

        static Exception Trace(Exception __exception) { if (__exception != null) Debug.Log("TRACE " + __exception); return null; }

        /// Clicks every tab, and everything that can be clicked on each tab, and logs what goes wrong. For checking all panels without a mouse.
        static IEnumerator Crawl(UIComponent ui)
        {
            var seen = new HashSet<string>(); var done = new HashSet<string>();
            Texts(ui, "start", seen);
            var tabs = ui.GetComponentsInChildren<UITabstrip>(true);
            int rounds = Math.Max(1, tabs.Sum(t => t.tabCount));
            foreach (var strip in tabs.DefaultIfEmpty(null))
                for (int i = 0; i < (strip == null ? 1 : strip.tabCount); i++)
                {
                    string where = "start";
                    if (strip != null)
                    {
                        if (!strip.isVisible) continue;
                        var tab = strip.tabs[i]; where = strip.name + "." + tab.name;
                        if (!tab.isVisible) continue;
                        if (!tab.isEnabled) Log("DISABLED tab " + where);
                        Log("CLICK " + where);
                        strip.selectedIndex = i; for (int n = 0; n < 4; n++) yield return null;
                        Texts(ui, where, seen);
                    }
                    foreach (var b in ui.GetComponentsInChildren<UIInteractiveComponent>().Cast<UIComponent>().Concat(ui.GetComponentsInChildren<UICheckBox>().Cast<UIComponent>()).ToArray())
                    {
                        if (b == null || !b.isVisible || !b.isEnabled || b.parent is UITabstrip || b is UITextField || b.GetComponentInParent<UIDropDown>() != null && !(b is UIDropDown)) continue;
                        var path = Path(b, ui.transform);
                        if (path.Contains("Close") || !done.Add(path)) continue;
                        Log("CLICK " + where + " " + path);
                        try { b.SimulateClick(); } catch (Exception e) { Debug.LogException(e); }
                        for (int n = 0; n < 2; n++) yield return null;
                        if (ui == null) { Log("GONE after " + path); yield break; }
                        if (!ui.isVisible) { Log("HIDDEN after " + path); ui.isVisible = true; ui.opacity = 1f; yield return null; }
                    }
                    Texts(ui, where + " after clicks", seen);
                }
        }

        /// The program starts the next view ahead of time. It makes the city, and waits here until a file says which panel to open.
        public const bool Waits = true;

        static string CommandLine(string name) { var all = Environment.GetCommandLineArgs(); int i = Array.IndexOf(all, name); return i < 0 || i + 1 >= all.Length ? null : all[i + 1]; }

        public static IEnumerator Run(UIView view, Func<string, UIComponent> load, string argText)
        {
            var args = Args(argText);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            PatchGame();
            Extras.PatchGame();
            Samples.Managers(load);
            Log("managers after " + watch.ElapsedMilliseconds + " ms");
            Samples.Everything();
            Log("samples after " + watch.ElapsedMilliseconds + " ms");

            if (UIView.Find("FullScreenContainer") == null) { var f = Plain(view, "FullScreenContainer", null); f.isInteractive = false; f.size = view.GetScreenResolution(); f.relativePosition = Vector3.zero; }
            UseGameAtlas(view, load);
            Samples.Templates(load);
            Samples.Library(view);
            Extras.City();
            if (Environment.GetCommandLineArgs().Contains("-cslRun"))
            {
                // In the order of the game: the mod is switched on, then the panels are made, then the city is loaded. Panels that the mod does not name are made when they are opened.
                Extras.Screen(view);
                Extras.Scene("IntroScreen");      // the game switches mods on while it starts; one that is switched on later takes it for a reload
                load("run:mod");
                Log("mod switched on after " + watch.ElapsedMilliseconds + " ms");
                foreach (var each in new[] { CommandLine("-cslMod") }.Concat((CommandLine("-cslAlsoMod") ?? "").Split('|')).Where(m => !string.IsNullOrEmpty(m)).SelectMany(m => Extras.PanelsOf(m, CommandLine("-cslXml"))).Distinct()) { Samples.Panel(each); Log("for the mods: " + each); }
                for (int i = 0; i < 3; i++) yield return null;
                Log("panels for the mod after " + watch.ElapsedMilliseconds + " ms");
            }
            Samples.Loaded();
            var order = CommandLine("-cslWait");
            if (order != null)
            {
                // the first panel takes the longest: its pictures and code get loaded. One that nobody sees does that now.
                foreach (var first in new[] { "HotelWorldInfoPanel", "CitizenWorldInfoPanel" }) try { var hidden = load("game:hidden/" + first); if (hidden != null) UnityEngine.Object.DestroyImmediate(hidden.gameObject); } catch (Exception e) { Log("not prepared " + first + ": " + e.Message); }
                Log("waiting after " + watch.ElapsedMilliseconds + " ms");
                int sync = QualitySettings.vSyncCount, rate = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = 30;
                while (!System.IO.File.Exists(order)) yield return null;
                QualitySettings.vSyncCount = sync; Application.targetFrameRate = rate;
                args = Args(System.IO.File.ReadAllText(order));
                watch.Reset(); watch.Start();
            }
            Action level = () =>
            {
                Extras.Scene("Game");
                // the game says that a level is about to be loaded before it is: mods that must change what the managers made hear it now
                try { var pre = typeof(LoadingManager).GetField("m_levelPreLoaded", All); var handler = pre == null ? null : pre.GetValue(ColossalFramework.Singleton<LoadingManager>.instance) as Delegate; if (handler != null) handler.DynamicInvoke(); }
                catch (Exception e) { Log("the level pre-load event failed: " + (e.InnerException ?? e).Message); }
                load("run:level");
            };
            if (view.GetComponent<ToolSteps>() == null) view.gameObject.AddComponent<ToolSteps>();
            Watch.Start_(view);
            if (args.ContainsKey("call")) view.StartCoroutine(Later(args));
            args.TryGetValue("panel", out var name); args.TryGetValue("variant", out var variant);
            // a mod's own scenario can be this one plus the steps that open its screens: see Scenarios/TMPE
            IEnumerator steps = null; ModSteps(view, args, level, ref steps);
            if (steps != null)
            {
                while (true)
                {
                    try { if (!steps.MoveNext()) break; } catch (Exception e) { Debug.LogException(e); break; }
                    yield return steps.Current;
                }
                yield break;
            }
            if (args.TryGetValue("class", out var type))
            {
                // a panel of the mod that can be made without data of its own
                var opened = OpenClass(view, type); yield return opened;
                // some windows hide themselves when they start
                for (int w = 0; w < 10; w++) yield return null;
                if (opened != null) { opened.isVisible = true; opened.BringToFront(); }
                if (args.ContainsKey("tree") && opened != null) { var fa = opened.GetType().GetField("allButtonsAtlas_", All); var av = fa == null ? null : fa.GetValue(opened) as UnityEngine.Object; Log("tree allButtonsAtlas_ field=" + (fa != null) + " clr-null=" + (fa == null || fa.GetValue(opened) == null) + " unity-null=" + (av == null)); foreach (var at in Resources.FindObjectsOfTypeAll<UITextureAtlas>()) if (at != null && at.name.Contains("TMPE") || at.name.Contains("MainMenu")) Log("tree atlas " + at.name + " sprites=" + at.count + " tex=" + (at.material == null || at.material.mainTexture == null ? "none" : at.material.mainTexture.width + "x" + at.material.mainTexture.height)); } if (args.ContainsKey("tree") && opened != null) foreach (var c in opened.GetComponentsInChildren<UIComponent>(true)) if (c != null) Log("tree " + c.GetType().Name + " " + c.name + (c is UIButton ? " atlas=" + (((UIButton)c).atlas == null ? "null" : ((UIButton)c).atlas.name + "(" + ((UIButton)c).atlas.count + ")") + " rawatlas=" + (Fake.Field(typeof(UIButton), "m_Atlas").GetValue(c) is UITextureAtlas ra ? ra.name : "null") + " bg=" + ((UIButton)c).normalBgSprite + " fg=" + ((UIButton)c).normalFgSprite + " color=" + ((UIButton)c).color + " opacity=" + ((UIButton)c).opacity : "") + " vis=" + c.isVisible + " size=" + c.size + " pos=" + c.relativePosition + " parent=" + (c.parent == null ? "" : c.parent.name));
                yield break;
            }
            var target = InstanceID.Empty;
            try { target = Variants.Make(name, variant); } catch (Exception e) { Debug.LogException(e); }
            if (name == "CitizenWorldInfoPanel" && target.Citizen == Samples.Tourist) name = "TouristWorldInfoPanel";
            var ui = Samples.Panel(name);
            if (ui == null) yield break;
            Log("panel made after " + watch.ElapsedMilliseconds + " ms");
            yield return null; yield return null; yield return null;       // the panel's own Start runs here
            if (Environment.GetCommandLineArgs().Contains("-cslRun"))
            {
                level();
                Extras.Moment(target);
                yield return null;
                for (int i = 0; i < 30; i++) yield return null;      // what the mod made when the city loaded runs its Start before the panel looks at the target
                Log("city loaded for the mod after " + watch.ElapsedMilliseconds + " ms");
            }

            // the copy of this panel for a tourist's car has no hotel line, which the game's code does expect
            foreach (var p in ui.GetComponentsInChildren<TouristWorldInfoPanel>(true))
            {
                var hotel = Fake.Field(typeof(TouristWorldInfoPanel), "m_Hotel"); var stay = Fake.Field(typeof(TouristWorldInfoPanel), "m_StayAt");
                if (!(hotel.GetValue(p) as UIComponent)) hotel.SetValue(p, Unseen<UIButton>(p.component));
                if (!(stay.GetValue(p) as UIComponent)) stay.SetValue(p, Unseen<UILabel>(p.component));
            }
            bool showFailed = false;
            // Transport Lines Manager makes the game's UpdateBindings of this panel call its own and stop (a transpiler). Here that did not take effect, so the game's own body ran on a panel that has none of its fields and failed every frame, and the mod's refresh never ran. The same is done here with a prefix.
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var modPanel = asm.GetType("TransportLinesManager.WorldInfoPanels.UVMPublicTransportWorldInfoPanel", false);
                var modUpdate = modPanel == null ? null : modPanel.GetMethod("UpdateBindings", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (modUpdate == null) continue;
                modUpdateBindings = modUpdate;
                new HarmonyLib.Harmony("CSLScenarioTLM").Patch(typeof(PublicTransportWorldInfoPanel).GetMethod("UpdateBindings", All | BindingFlags.DeclaredOnly), prefix: new HarmonyLib.HarmonyMethod(typeof(Scenario).GetMethod("ModUpdateBindings", BindingFlags.Static | BindingFlags.NonPublic)));
                Log("UpdateBindings of the mod used for the line panel");
                // The options a modder wants to see at work are switched on (they are off in a new setup): the line number in an auto name, and the separate weekend profile when Real Time is also loaded.
                try
                {
                    var cfgType = asm.GetType("TransportLinesManager.Data.DataContainers.TLMBaseConfigXML");
                    foreach (var cfgName in new[] { "Instance", "CurrentContextConfig" })
                    {
                        var cfgProp = cfgType.GetProperty(cfgName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        var cfg = cfgProp == null ? null : cfgProp.GetValue(null, null);
                        if (cfg == null) continue;
                        cfgType.GetProperty("AddLineCodeInAutoname").SetValue(cfg, true, null);
                        cfgType.GetProperty("AllowRealTimeWeekendProfile").SetValue(cfg, true, null);
                    }
                    Log("options switched on for the line panel");
                }
                catch (Exception e0) { Log("options not switched on: " + (e0.InnerException ?? e0).Message); }
                // The game date is shown unless day and night are on, which is what the "show daytime" checkbox needs.
                try { var sim = ColossalFramework.Singleton<SimulationManager>.instance; if (sim != null) sim.m_enableDayNight = true; } catch (Exception) { }
                // A few bus models for the model list and a few depots for the depot list of the line panel.
                try
                {
                    var busLine = ColossalFramework.Singleton<TransportManager>.instance.m_lines.m_buffer[1].Info;
                    int model = 0;
                    foreach (var modelName in new[] { "Regular Bus", "Articulated Bus", "Double Decker Bus", "Electric Bus", "Hybrid Bus" })
                    {
                        var vehicle = Samples.Info<VehicleInfo>(modelName, ItemClass.Service.PublicTransport);
                        vehicle.m_class.m_subService = ItemClass.SubService.PublicTransportBus; vehicle.m_class.m_level = ItemClass.Level.Level1;
                        vehicle.m_vehicleType = VehicleInfo.VehicleType.Car;
                        var busAi = vehicle.gameObject.AddComponent<BusAI>(); busAi.m_info = vehicle; vehicle.m_vehicleAI = busAi;
                        busAi.m_transportInfo = busLine; busAi.m_passengerCapacity = 30 + model * 15;
                        Samples.AddPrefab(vehicle); model++;
                    }
                    ushort depotId = 300;
                    foreach (var depotName in new[] { "Harbor Bus Depot", "Sunset Park Bus Depot", "Old Town Bus Garage" })
                    {
                        DepotAI depotAi;
                        Fake.AddBuilding<DepotAI>(depotId, depotName, ItemClass.Service.PublicTransport, out depotAi);
                        depotAi.m_info.m_class.m_subService = ItemClass.SubService.PublicTransportBus;
                        depotAi.m_transportInfo = busLine; depotAi.m_maxVehicleCount = 20;
                        ColossalFramework.Singleton<BuildingManager>.instance.m_buildings.m_buffer[depotId].m_position = new Vector3(100 + (depotId - 300) * 220, 0, 160 - (depotId - 300) * 90);
                        var serviceList = ColossalFramework.Singleton<BuildingManager>.instance.GetServiceBuildings(ItemClass.Service.PublicTransport); if (serviceList != null) serviceList.Add(depotId); else Log("service building list missing");
                        depotId++;
                    }
                    // the models of the line (the list on the model tab) are the ones picked for it
                    var utilsType = asm.GetType("TransportLinesManager.Utils.TLMLineUtils");
                    try { utilsType.GetMethod("GetBudgetMultiplierLineWithIndexes", BindingFlags.Static | BindingFlags.Public).Invoke(null, new object[] { (ushort)1 }); } catch (Exception e3) { Log("budget init: " + (e3.InnerException ?? e3).Message); }
                    var effective = utilsType.GetMethod("GetEffectiveExtensionForLine", BindingFlags.Static | BindingFlags.Public).Invoke(null, new object[] { (ushort)1, null });
                    var extMethods = asm.GetType("TransportLinesManager.Data.Extensions.ExtensionStaticExtensionMethods");
                    var addAsset = extMethods.GetMethods(BindingFlags.Static | BindingFlags.Public).First(m => m.Name == "AddAssetToLine").MakeGenericMethod(effective.GetType());
                    var targetType = addAsset.GetParameters()[5].ParameterType;
                    int picked = 0;
                    foreach (var modelName in new[] { "Regular Bus", "Articulated Bus" })
                    {
                        try { addAsset.Invoke(null, new object[] { effective, (ushort)1, modelName, (30 + picked * 15).ToString(), "10", Enum.ToObject(targetType, 0) }); picked++; }
                        catch (Exception e2) { Log("model not picked " + modelName + ": " + (e2.InnerException ?? e2).Message); }
                    }
                    Log("models picked for the line: " + picked);
                    Log("buses and depots added");
                }
                catch (Exception e) { Log("no buses and depots: " + (e.InnerException ?? e)); }
                // A week of fake figures for the report tabs (income and expense, passengers by kind, age, gender, wealth) so the tables are not all zero.
                try
                {
                    var statsType = asm.GetType("TransportLinesManager.Data.Managers.TLMTransportLineStatusesManager");
                    object statsInstance = null;
                    var flatten = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
                    var instanceField = statsType.GetField("instance", flatten) ?? statsType.GetField("Instance", flatten); if (instanceField != null) statsInstance = instanceField.GetValue(null);
                    var instanceProperty = statsType.GetProperty("instance", flatten) ?? statsType.GetProperty("Instance", flatten); if (statsInstance == null && instanceProperty != null) statsInstance = instanceProperty.GetValue(null, null);
                    if (statsInstance == null) { Log("report figures: no manager instance"); statsInstance = Activator.CreateInstance(statsType); }
                    int filled = 0;
                    foreach (var dataField in statsType.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
                    {
                        if (!dataField.Name.StartsWith("m_linesData")) continue;
                        var rows = dataField.GetValue(statsInstance) as Array;
                        var elementType = rows.GetType().GetElementType().GetElementType();
                        for (int line = 1; line < 40; line++)
                            for (int cycle = 0; cycle < 17; cycle++)
                            {
                                var row = rows.GetValue(line * 17 + cycle) as Array;
                                for (int k = 0; k < row.Length; k++)
                                {
                                    long v = (cycle * 37 + k * 53 + line * 11) % 97;
                                    if (elementType == typeof(long)) v = k == 1 ? (3000 + v * 40) * 100 : (1800 + v * 25) * 100;
                                    else if (elementType == typeof(int)) v = k == 0 ? 120 + v : k == 1 ? 20 + v / 4 : 15 + v / 5;
                                    else v = 3 + v / 3;
                                    row.SetValue(Convert.ChangeType(v, elementType), k);
                                }
                            }
                        filled++;
                    }
                    Log("report figures filled: " + filled);
                }
                catch (Exception e) { Log("no report figures: " + (e.InnerException ?? e).Message); }
            }
            if (args.ContainsKey("trace2")) foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) { var tt = asm.GetType("TransportLinesManager.WorldInfoPanels.UVMPublicTransportWorldInfoPanel", false); if (tt == null) continue; var mm = tt.GetMethod("UpdateBindings", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); Log("trace2 on " + mm); new HarmonyLib.Harmony("CSLTrace2").Patch(mm, finalizer: new HarmonyLib.HarmonyMethod(typeof(Scenario).GetMethod("Trace2", BindingFlags.Static | BindingFlags.NonPublic))); }
            if (args.ContainsKey("trace")) new HarmonyLib.Harmony("CSLTrace").Patch(typeof(PublicTransportWorldInfoPanel).GetMethod("OnSetTarget", All), finalizer: new HarmonyLib.HarmonyMethod(typeof(Scenario).GetMethod("Trace", All)));
            var info = ui.GetComponents<MonoBehaviour>().OfType<WorldInfoPanel>().FirstOrDefault();
            if (info != null)
            {
                showFailed = false;
                // a mod's first look at the target can fail while its own panels are still being made, the game then shows it again on the next click: so a second try
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        typeof(WorldInfoPanel).GetMethods(All).First(m => m.Name == "Show" && m.IsGenericMethodDefinition && m.GetParameters().Length == 2)
                            .MakeGenericMethod(info.GetType()).Invoke(null, new object[] { Vector3.zero, target });
                        break;
                    }
                    catch (Exception e) { if (attempt == 1) Debug.LogException(e.InnerException ?? e); else { showFailed = true; Log("first show failed: " + (e.InnerException ?? e).GetType().Name); } }
                    yield return null; yield return null;
                }
            }
            try { ui.isVisible = true; } catch (Exception e) { Debug.LogException(e.InnerException ?? e); }
            Extras.CityLoaded(ui);
            Extras.Open(name, ui);
            ui.opacity = 1f;
            ui.BringToFront();
            Extras.Keep(name, ui);
            for (int i = 0; i < 3; i++) { yield return null; ui.relativePosition = new Vector3(100f, 60f); }
            // "press=TabPolicies,PolicyButton" clicks these parts of the panel after it opened, to check buttons without a mouse
            if (args.ContainsKey("crawl")) { var crawl = Crawl(ui); while (crawl.MoveNext()) yield return crawl.Current; }
            if (args.ContainsKey("press")) for (int i = 0; i < 30; i++) yield return null;      // let what the mod made at start run its Start first
            if (args.TryGetValue("press", out var press))
                foreach (var part in press.Split(','))
                {
                    var button = ui.GetComponentsInChildren<UIComponent>().FirstOrDefault(c => c.name == part && c.isVisible);
                    Log("press " + part + (button == null ? ": not found" : button.isEnabled ? "" : ": disabled"));
                    if (button != null) button.SimulateClick();
                    for (int i = 0; i < 3; i++) yield return null;
                    Log("after " + part + " visible=" + ui.isVisible);
                }
            if (showFailed && info != null)      // a mod that was not ready for the first look at the target gets a second one, after the panel is open, as when someone clicks it again
            {
                // the mod's own static handlers are called directly (the game's patched one fails from here for a reason not found yet)
                foreach (var handler in AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.GlobalAssemblyCache && !a.FullName.StartsWith("Assembly-CSharp") && !a.FullName.StartsWith("Unity") && !a.FullName.StartsWith("Colossal") && !a.FullName.StartsWith("0Harmony") && !a.FullName.StartsWith("System") && !a.FullName.StartsWith("mscorlib")).SelectMany(a => { try { return a.GetTypes(); } catch { return new Type[0]; } }).Where(x => x.Name.EndsWith(info.GetType().Name)).Select(x => x.GetMethod("OnSetTarget", All | System.Reflection.BindingFlags.Static, null, Type.EmptyTypes, null)).Where(m => m != null))
                    try { handler.Invoke(null, null); Log("second look done: " + handler.DeclaringType.Name); } catch (Exception e) { Log("second look failed: " + (e.InnerException ?? e).GetType().Name); }
                for (int i = 0; i < 5; i++) yield return null;
            }
            if (args.TryGetValue("probe", out var probe))      // "probe=Type.Method" calls a static probeMethod of the mod and logs what it throws, with the full stack
            {
                var probeParts = probe.Split('#');
                if (probe == "tooltip") { var tip = UIView.GetAView().defaultTooltipBox as UILabel; if (tip != null) { tip.text = "A tooltip: shows how the game's hints look"; tip.isVisible = true; tip.relativePosition = new Vector3(700f, 300f); tip.BringToFront(); for (int i = 0; i < 5; i++) yield return null; } }
                if (probe.StartsWith("hide:")) { foreach (var c in UIView.GetAView().GetComponentsInChildren<UIComponent>().Where(c => c.name == probe.Substring(5))) c.isVisible = false; for (int i = 0; i < 5; i++) yield return null; }
                if (probe == "atlas") { var tab = UIView.GetAView().GetComponentsInChildren<UIButton>().First(c => c.name == "Default"); var logo = tab.GetComponentsInChildren<UISprite>().First(); var win = UIView.GetAView().GetComponentsInChildren<UIComponent>().First(c => c.name == "VariationPanel"); Func<UITextureAtlas, string> d = a => a == null ? "null" : a.name + "#" + a.GetHashCode() + " mat=" + (a.material == null ? "null" : a.material.name + " shader=" + a.material.shader.name + " tex=" + (a.material.mainTexture == null ? "null" : a.material.mainTexture.width + "x" + a.material.mainTexture.height)); Log("atlas tab " + d(tab.atlas)); Log("atlas logo " + d(logo.atlas)); Log("atlas win " + d(((UIPanel)win).atlas)); Log("atlas default " + d(UIView.GetAView().defaultAtlas)); Log("tab pos " + tab.absolutePosition + " logo pos " + logo.absolutePosition + " tabcolor " + tab.color + " logocolor " + logo.color + " text=" + tab.text + " render=" + tab.renderOrder + "-" + logo.renderOrder); }
                if (probe == "swap") { var good = ((UIPanel)UIView.GetAView().GetComponentsInChildren<UIComponent>().First(c => c.name == "VariationPanel")).atlas; var bad = UIView.GetAView().defaultAtlas; int n = 0; foreach (var c in UIView.GetAView().GetComponentsInChildren<UIComponent>(true)) { var b = c as UIButton; var s = c as UISprite; if (b != null && b.atlas == bad) { b.atlas = good; n++; } if (s != null && s.atlas == bad) { s.atlas = good; n++; } } Log("swapped " + n); for (int i = 0; i < 5; i++) yield return null; }
                if (probe == "enabled") foreach (var c in UIView.GetAView().GetComponentsInChildren<UIComponent>(true).Where(c => c.name == "AutoColor" || c.name == "AutoName" || c.name == "Default" && c is UIButton)) Log("enabled " + c.name + " enabled=" + c.isEnabled + " interactive=" + c.isInteractive + " visible=" + c.isVisible + " parent=" + c.parent.name);
                if (probe == "colorfield") { var field = UIView.GetAView().GetComponentsInChildren<UIColorField>().FirstOrDefault(c => c.isVisible); if (field == null) Log("colorfield: none"); else { Log("colorfield " + field.name + " parent=" + field.parent.name + " enabled=" + field.isEnabled); typeof(UIColorField).GetMethod("OpenPopup", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(field, null); var popupField = Fake.Field(typeof(UIColorField), "m_Popup"); Log("colorfield right after click popup=" + ((popupField.GetValue(field) as UnityEngine.Object) != null)); for (int i = 0; i < 40; i++) { yield return null; if (i == 1 || i == 10 || i == 39) Log("colorfield frame " + i + " popup=" + ((popupField.GetValue(field) as UnityEngine.Object) != null) + " pickers=" + UnityEngine.Object.FindObjectsOfType<UIColorPicker>().Length + " visible=" + UnityEngine.Object.FindObjectsOfType<UIColorPicker>().Count(p => p.component != null && p.component.isVisible)); } } }
                if (probe == "stopname") { var labs = UIView.GetAView().GetComponentsInChildren<UILabel>().Where(c => c.name == "PassengerCount").ToList(); Log("stopname labels=" + labs.Count + " visible=" + labs.Count(c => c.isVisible)); var lab = labs.First(); var fld = lab.parent.parent.Find<UITextField>("StopNameField"); try { lab.SimulateClick(); } catch (Exception clickError) { Log("stopname click failed: " + clickError); } for (int i = 0; i < 30; i++) { yield return null; if (i == 0 || i == 2 || i == 10 || i == 29) Log("stopname frame " + i + " fieldVisible=" + fld.isVisible + " hasFocus=" + fld.hasFocus + " labelVisible=" + lab.isVisible + " text=" + fld.text); } }
                if (probe == "star") { var btn = UIView.GetAView().GetComponentsInChildren<UIButton>().Where(c => c.name == "StopButton" && c.isVisible).Skip(1).First(); Log("star before=" + btn.normalBgSprite + " tip=" + btn.tooltip); var mouseUp = (MouseEventHandler)typeof(UIComponent).GetField("eventMouseUp", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(btn); var mouseParam = (UIMouseEventParameter)Activator.CreateInstance(typeof(UIMouseEventParameter), true); typeof(UIMouseEventParameter).GetField("m_Buttons", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(mouseParam, UIMouseButton.Right); Log("star handlers=" + (mouseUp == null ? 0 : mouseUp.GetInvocationList().Length)); if (mouseUp != null) mouseUp(btn, mouseParam); for (int i = 0; i < 10; i++) yield return null; Log("star sprite=" + btn.normalBgSprite + " enabled=" + btn.isEnabled); }
                if (probe == "hit") { foreach (var nm in new[] { "PassengerCount", "StopButton" }) { var tgt = UIView.GetAView().GetComponentsInChildren<UIComponent>().First(c => c.name == nm && c.isVisible); var center = tgt.absolutePosition + new Vector3(tgt.width / 2f, tgt.height / 2f, 0); var hits = UIView.GetAView().GetComponentsInChildren<UIComponent>().Where(c => c.isVisible && c.enabled && c.isInteractive && c.renderOrder >= 0 && center.x >= c.absolutePosition.x && center.x <= c.absolutePosition.x + c.width && center.y >= c.absolutePosition.y && center.y <= c.absolutePosition.y + c.height).OrderByDescending(c => c.renderOrder).Take(4).Select(c => c.name + "(" + c.GetType().Name + ")@" + c.renderOrder).ToArray(); Log("hit " + nm + " at " + center + ": " + string.Join(" > ", hits)); } }
                if (probe == "starsprite") { var sb = UIView.GetAView().GetComponentsInChildren<UIButton>().First(c => c.name == "StopButton" && c.isVisible); var sa = sb.atlas; Log("starsprite sprite=" + sb.normalBgSprite + " atlas=" + (sa == null ? "null" : sa.name + "#" + sa.GetHashCode() + " count=" + sa.count) + " found=" + (sa != null && sa[sb.normalBgSprite] != null) + " default=" + UIView.GetAView().defaultAtlas.GetHashCode() + " defaultFound=" + (UIView.GetAView().defaultAtlas[sb.normalBgSprite] != null) + " size=" + sb.size + " color=" + sb.color + " fg=" + sb.normalFgSprite); }
                if (probe == "cam") { var cc = ToolsModifierControl.cameraController; Log("cam controller=" + (cc != null)); var wip = UnityEngine.Object.FindObjectOfType<PublicTransportWorldInfoPanel>(); Log("cam panel=" + (wip != null)); var mk = Fake.Field(typeof(WorldInfoPanel), "m_LocationMarker").GetValue(wip) as UnityEngine.Object; var rb = Fake.Field(typeof(WorldInfoPanel), "m_ShowHideRoutesButton").GetValue(wip) as UnityEngine.Object; Log("cam marker=" + (mk != null) + " routes=" + (rb != null)); try { Log("cam hasTarget=" + cc.HasTarget((InstanceID)Fake.Field(typeof(WorldInfoPanel), "m_InstanceID").GetValue(wip))); } catch (Exception e) { Log("cam hasTarget failed: " + e); } try { var mi = typeof(WorldInfoPanel).GetMethod("UpdateBindings", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly); Log("cam base found=" + (mi != null)); mi.Invoke(wip, null); Log("cam base ok"); } catch (Exception e) { Log("cam base failed: " + (e.InnerException ?? e)); } }
                if (probe == "il") { try { var original = typeof(PublicTransportWorldInfoPanel).GetMethod("UpdateBindings", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly); var list = HarmonyLib.PatchProcessor.GetCurrentInstructions(original); int n = 0; foreach (var ins in list) { if (n++ < 40) Log("il " + n + " " + ins.opcode + " " + ins.operand); } Log("il total " + list.Count); } catch (Exception e) { Log("il failed " + e); } }
                if (probe == "patches") { foreach (var mname in new[] { "UpdateBindings", "OnSetTarget", "Start", "OnGotFocus" }) { var original = typeof(PublicTransportWorldInfoPanel).GetMethod(mname, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly); var pinfo = HarmonyLib.Harmony.GetPatchInfo(original); Log("patches " + mname + ": " + (pinfo == null ? "none" : "prefix=" + pinfo.Prefixes.Count + " postfix=" + pinfo.Postfixes.Count + " transpilers=" + pinfo.Transpilers.Count + " finalizers=" + pinfo.Finalizers.Count + " owners=" + string.Join(",", pinfo.Owners.ToArray()))); } }
                if (probe == "nullfields") { var wip2 = UnityEngine.Object.FindObjectOfType<PublicTransportWorldInfoPanel>(); foreach (var fi in typeof(PublicTransportWorldInfoPanel).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)) if (!fi.FieldType.IsValueType && fi.GetValue(wip2) == null) Log("nullfield " + fi.Name + " " + fi.FieldType.Name); }
                if (probe == "act") { var all = UIView.GetAView().GetComponentsInChildren<UIComponent>(true); var cf = all.OfType<UIColorField>().First(c => c.name == "ColorField"); var lineId = (ushort)1; Log("act color before=" + TransportManager.instance.GetLineColor(lineId)); cf.selectedColor = new Color32(220, 30, 30, 255); for (int i = 0; i < 10; i++) yield return null; Log("act color after=" + TransportManager.instance.GetLineColor(lineId) + " field=" + cf.selectedColor); var dds = all.OfType<UIDropDown>().Where(c => c.isVisible).ToList(); Log("act dropdowns=" + string.Join(",", dds.Select(d => d.name + "[" + d.items.Length + "]=" + d.selectedIndex).ToArray())); var start = dds.FirstOrDefault(d => d.name == "Dropdown"); var pre = dds.First(d => d.name == "LinePrefixDropDown"); pre.selectedIndex = 3; for (int i = 0; i < 5; i++) yield return null; var an = all.First(c => c.name == "AutoName" && c.isVisible); an.SimulateClick(); for (int i = 0; i < 10; i++) yield return null; Log("act name=" + TransportManager.instance.GetLineName(lineId) + " prefixIdx=" + pre.selectedIndex); if (start != null) { Log("act start before idx=" + start.selectedIndex + " first=" + TransportManager.instance.m_lines.m_buffer[lineId].m_stops + " get2=" + TransportManager.instance.m_lines.m_buffer[lineId].GetStop(2) + " items=" + string.Join("|", start.items)); start.selectedIndex = 2; for (int i = 0; i < 10; i++) yield return null; Log("act start after idx=" + start.selectedIndex + " first=" + TransportManager.instance.m_lines.m_buffer[lineId].m_stops); } }
                if (probe == "specific") { var al = UIView.GetAView().GetComponentsInChildren<UIComponent>(true); Func<string> st = () => string.Join(" ", al.Where(c => c.name == "ShowAbsoluteCheckbox" || c.name == "AutoAdjustAbsoluteCounts" || c.name == "UseSeparateWeekendProfile").Select(c => c.name + "=" + c.isVisible + "@" + c.relativePosition.y).ToArray()); Log("specific before " + st()); var chk = al.OfType<UICheckBox>().First(c => c.isVisible && c.text == "Use specific config in this line"); chk.isChecked = true; for (int i = 0; i < 15; i++) yield return null; Log("specific after " + st() + " checked=" + chk.isChecked); var strip = al.OfType<UITabstrip>().First(c => c.name == "LineConfig_Tabstrip"); Log("specific tabs=" + strip.tabCount + " visibleTabs=" + string.Join(",", strip.components.Select(c => c.name + ":" + c.isVisible).ToArray())); for (int ti = 0; ti < strip.tabCount; ti++) { strip.selectedIndex = ti; for (int i = 0; i < 6; i++) yield return null; Log("specific tab " + ti + " " + st()); } }
                if (probe.StartsWith("tab:")) { var strip2 = UIView.GetAView().GetComponentsInChildren<UITabstrip>().First(c => c.name == "LineConfig_Tabstrip"); strip2.selectedIndex = int.Parse(probe.Substring(4)); for (int i = 0; i < 20; i++) yield return null; }
                if (probe == "daytime") { var strip3 = UIView.GetAView().GetComponentsInChildren<UITabstrip>().First(c => c.name == "LineConfig_Tabstrip"); strip3.selectedIndex = 2; for (int i = 0; i < 20; i++) yield return null; var dayCheck = UIView.GetAView().GetComponentsInChildren<UICheckBox>().First(c => c.isVisible && c.text.StartsWith("Show daytime")); dayCheck.isChecked = true; for (int i = 0; i < 20; i++) yield return null; Log("daytime checked=" + dayCheck.isChecked); }
                if (probe == "hover") { var tipOwner = UIView.GetAView().GetComponentsInChildren<UIButton>().First(c => c.isVisible && c.name == "AutoName"); var hoverParam = (UIMouseEventParameter)Activator.CreateInstance(typeof(UIMouseEventParameter), true); var enter = typeof(UIComponent).GetMethod("OnTooltipEnter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); var hover = typeof(UIComponent).GetMethod("OnTooltipHover", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); Fake.Field(typeof(UIComponent), "m_IsMouseHovering").SetValue(tipOwner, true); enter.Invoke(tipOwner, new object[] { hoverParam }); Fake.Field(typeof(UIComponent), "m_HoveringStartTime").SetValue(tipOwner, -100f); for (int i = 0; i < 60; i++) { yield return null; try { hover.Invoke(tipOwner, new object[] { hoverParam }); } catch (Exception he) { Log("hover failed " + (he.InnerException ?? he).Message); break; } var tb = UIView.GetAView().defaultTooltipBox; if (i % 20 == 19) Log("hover delay=" + UIView.GetAView().tooltipDelay + " start=" + Fake.Field(typeof(UIComponent), "m_HoveringStartTime").GetValue(tipOwner) + " now=" + Time.realtimeSinceStartup + " tip=[" + tipOwner.tooltip + "] box=" + (tipOwner.tooltipBox != null) + " frame " + i + " box visible=" + (tb != null && tb.isVisible) + " text=" + (tb is UILabel ? ((UILabel)tb).text : "") + " showing=" + Fake.Field(typeof(UIComponent), "m_TooltipShowing").GetValue(tipOwner)); } }
                if (probe == "find") { foreach (var vn in new[] { "Regular Bus", "Electric Bus", "Hybrid Bus" }) Log("find " + vn + " = " + (PrefabCollection<VehicleInfo>.FindLoaded(vn) != null)); }
                if (probe == "stoptips") { foreach (var b in UIView.GetAView().GetComponentsInChildren<UIButton>().Where(c => c.isVisible && c.width < 40 && c.parent != null)) Log("stoptip " + b.parent.name + "/" + b.parent.parent.name + "/" + b.name + " tip=[" + b.tooltip + "] interactive=" + b.isInteractive + " enabled=" + b.isEnabled + " key=" + b.tooltipLocaleID); }
                if (probe == "tree") { foreach (var w in UIView.GetAView().GetComponentsInChildren<UIComponent>(true).Where(c => c.GetType().Name == "MainMenuWindow")) foreach (var c in w.GetComponentsInChildren<UIComponent>(true)) Log("tree " + c.GetType().Name + " " + c.name + (c is UIButton ? " atlas=" + (((UIButton)c).atlas == null ? "null" : ((UIButton)c).atlas.name + "(" + ((UIButton)c).atlas.count + ")") + " rawatlas=" + (Fake.Field(typeof(UIButton), "m_Atlas").GetValue(c) is UITextureAtlas ra ? ra.name : "null") + " bg=" + ((UIButton)c).normalBgSprite + " fg=" + ((UIButton)c).normalFgSprite + " color=" + ((UIButton)c).color + " opacity=" + ((UIButton)c).opacity : "") + " vis=" + c.isVisible + " size=" + c.size + " pos=" + c.relativePosition + " parent=" + (c.parent == null ? "" : c.parent.name)); }
                if (probe == "sprites") foreach (var c in UIView.GetAView().GetComponentsInChildren<UIComponent>().Where(c => c.name == "Default" || c.name == "TabIcon" || c.name == "AutoColor").Take(6)) { var s = c as UISprite; var b = c as UIButton; Log("sprites " + c.name + " atlas=" + (c is UIButton ? ((UIButton)c).atlas : ((UISprite)c).atlas) + " color=" + c.color + " opacity=" + c.opacity + " size=" + c.size + " vis=" + c.isVisibleSelf + " enabled=" + c.isEnabled + " bg=" + (b != null ? b.normalBgSprite : "") + " sprite=" + (s != null ? s.spriteName : "") + " found=" + (b != null ? (b.atlas != null && b.atlas[b.normalBgSprite] != null).ToString() : (s != null && s.atlas != null && s.atlas[s.spriteName] != null).ToString())); }
                if (probe == "buildings") { var bm = ColossalFramework.Singleton<BuildingManager>.instance; for (int i = 1; i < bm.m_buildings.m_buffer.Length; i++) { ref Building b = ref bm.m_buildings.m_buffer[i]; if (b.m_flags != Building.Flags.None) Log("building " + i + " info=" + (b.Info == null ? "NULL" : b.Info.name) + " flags=" + b.m_flags + " pos=" + b.m_position); } }
                var probeType = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return new Type[0]; } }).FirstOrDefault(x => x.Name == probeParts[0]);
                var probeMethod = probeType == null ? null : probeType.GetMethod(probeParts[1], All);
                try { Log("probe " + probe + " -> " + (probeMethod == null ? "not found" : "" + probeMethod.Invoke(null, new object[probeMethod.GetParameters().Length]))); }
                catch (Exception e) { Log("probe threw: " + (e.InnerException ?? e)); }
            }
            yield return ui;
            Log("done after " + watch.ElapsedMilliseconds + " ms");
        }
    }
}
