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

        // A mod's own scenario can be this one plus a file that fills in these: its project then includes Game/Scenario.cs too.

        /// Opens the mod's own screens instead of a panel.
        static partial void ModSteps(UIView view, Dictionary<string, string> args, Action level, ref IEnumerator steps);

        /// Adds what the mod needs in the city, after the city was loaded and before the panel is shown.
        static partial void BeforePanelOpens(Dictionary<string, string> args);

        /// Changes or tests the panel once it is open.
        static partial void AfterPanelOpened(Dictionary<string, string> args, UIComponent panel);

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
            Watch.StartIfAsked(view);
            if (args.ContainsKey("call")) view.StartCoroutine(Later(args));
            args.TryGetValue("panel", out var name); args.TryGetValue("variant", out var variant);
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
            BeforePanelOpens(args);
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
            AfterPanelOpened(args, ui);
            yield return ui;
            Log("done after " + watch.ElapsedMilliseconds + " ms");
        }
    }
}
