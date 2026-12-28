using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Checks an open panel without a mouse. What happens is written to the log.</summary>
    static class PanelTests
    {
        /// <summary>Texts that should have been replaced, such as "{0:N0}", "Template" and names of missing texts.</summary>
        static readonly Regex leftover = new Regex(
            @"\{\d|Template|[Ll]orem|[A-Z]{3,}_[A-Z]{2,}|placeholder|123\.456|^Title$|^TITLE$|^Bandname|fgdf|\]:0|:0$|xxx|wanna|9001|NaN");

        /// <summary>Clicks every tab, and everything that can be clicked on each tab, and logs what goes wrong.</summary>
        public static IEnumerable Crawl(UIComponent ui)
        {
            var seen = new HashSet<string>();
            var clicked = new HashSet<string>();
            LogLeftovers(ui, "start", seen);
            var strips = ui.GetComponentsInChildren<UITabstrip>(true);
            if (strips.Length == 0)
                foreach (var step in ClickAll(ui, "start", seen, clicked)) yield return step;
            foreach (var strip in strips)
                for (int i = 0; i < strip.tabCount; i++)
                {
                    var tab = strip.tabs[i];
                    if (!strip.isVisible || !tab.isVisible) continue;
                    var where = strip.name + "." + tab.name;
                    if (!tab.isEnabled) Log("DISABLED tab " + where);
                    Log("CLICK " + where);
                    strip.selectedIndex = i;
                    for (int frame = 0; frame < 4; frame++) yield return null;
                    LogLeftovers(ui, where, seen);
                    foreach (var step in ClickAll(ui, where, seen, clicked)) yield return step;
                    if (ui == null) yield break;
                }
        }

        static IEnumerable ClickAll(UIComponent ui, string where, HashSet<string> seen, HashSet<string> clicked)
        {
            var buttons = ui.GetComponentsInChildren<UIInteractiveComponent>().Cast<UIComponent>();
            var boxes = ui.GetComponentsInChildren<UICheckBox>().Cast<UIComponent>();
            foreach (var part in buttons.Concat(boxes).ToArray())
            {
                if (part == null || !CanClick(part)) continue;
                var path = PathOf(part, ui.transform);
                if (path.Contains("Close") || !clicked.Add(path)) continue;
                Log("CLICK " + where + " " + path);
                try
                {
                    part.SimulateClick();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
                for (int frame = 0; frame < 2; frame++) yield return null;
                if (ui == null)
                {
                    Log("GONE after " + path);
                    yield break;
                }
                if (ui.isVisible) continue;
                Log("HIDDEN after " + path);
                ui.isVisible = true;
                ui.opacity = 1f;
                yield return null;
            }
            LogLeftovers(ui, where + " after clicks", seen);
        }

        static bool CanClick(UIComponent part)
        {
            if (!part.isVisible || !part.isEnabled || part.parent is UITabstrip || part is UITextField) return false;
            return part is UIDropDown || part.GetComponentInParent<UIDropDown>() == null;
        }

        static string PathOf(Component part, Transform top)
        {
            return part.transform == top || part.transform.parent == null ? part.name : part.name + "<" + part.transform.parent.name;
        }

        static void LogLeftovers(UIComponent ui, string where, HashSet<string> seen)
        {
            foreach (var part in ui.GetComponentsInChildren<UITextComponent>().Where(p => p.isVisible && p.text != null && leftover.IsMatch(p.text)))
                if (seen.Add(part.name + part.text)) Log("TEXT [" + where + "] " + PathOf(part, ui.transform) + " = " + part.text.Replace("\n", " "));
        }

        /// <summary>"press=TabPolicies,PolicyButton" clicks these parts of the panel.</summary>
        public static IEnumerable Press(UIComponent ui, string parts)
        {
            for (int frame = 0; frame < 30; frame++) yield return null;      // let what the mod made at start run its Start first
            foreach (var part in parts.Split(','))
            {
                var button = ui.GetComponentsInChildren<UIComponent>().FirstOrDefault(c => c.name == part && c.isVisible);
                Log("press " + part + (button == null ? ": not found" : button.isEnabled ? "" : ": disabled"));
                if (button != null) button.SimulateClick();
                for (int frame = 0; frame < 3; frame++) yield return null;
                Log("after " + part + " visible=" + ui.isVisible);
            }
        }

        /// <summary>"call=Some.Type,Method,Method" calls methods of a mod's window (its static Instance) once the panel is open, as its keys would.
        /// "shot" is the file for a picture of the whole window after that.</summary>
        public static IEnumerator Call(Dictionary<string, string> args)
        {
            yield return new WaitForSeconds(4f);
            var names = args["call"].Split(',');
            foreach (var method in names.Skip(1))
            {
                try
                {
                    var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(names[0], false)).First(t => t != null);
                    type.GetMethod(method, All).Invoke(type.GetProperty("Instance", All).GetValue(null, null), null);
                    Log("called " + method);
                }
                catch (Exception e)
                {
                    Debug.LogException(e.InnerException ?? e);
                }
                yield return new WaitForSeconds(0.5f);
            }
            yield return new WaitForSeconds(1f);
            if (!args.TryGetValue("shot", out var file)) yield break;
            yield return new WaitForEndOfFrame();
            var picture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            picture.Apply();
            File.WriteAllBytes(file, picture.EncodeToPNG());
        }
    }
}
