using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColossalFramework.UI;
using Commons.Utils.UtilitiesClasses;
using TransportLinesManager.Data.Base;
using TransportLinesManager.Data.Extensions;
using TransportLinesManager.Interfaces;
using TransportLinesManager.Utils;
using UnityEngine;
using static CSLScenario.Fake;
using Profile = TransportLinesManager.Data.Extensions.ExtensionStaticExtensionMethods.ProfileTarget;

/// <summary>Gives the sample bus line three time slots with different percents and opens TLM's vehicle selection tab. Only the data is made here, all of the panel is TLM's own.
/// "click=1" also presses the "apply to all hours" button.</summary>
public static class TlmHours
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const ushort Line = 1;
    static readonly string[] models = { "Regular Bus", "Articulated Bus", "Electric Bus" };
    // in the order they are stored, not sorted by hour, as when a player adds an hour later
    static readonly int[] hours = { 0, 17, 8 };
    static readonly int[,] percents = { { 100, 40, 70 }, { 20, 90, 55 }, { 10, 60, 35 } };     // model, slot

    static Type Tlm(string name) { return typeof(TransportAsset).Assembly.GetType("TransportLinesManager." + name, true); }
    static IBasicExtension Ext() { return (IBasicExtension)Tlm("Utils.TLMLineUtils").GetMethod("GetEffectiveExtensionForLine", All).Invoke(null, new object[] { Line, null }); }

    public static void Show()
    {
        var args = Args(Environment.GetCommandLineArgs().SkipWhile(a => a != "-cslScenarioArgs").Skip(1).FirstOrDefault());
        if (args.ContainsKey("sharp")) { Field(typeof(UIView), "m_PreserveSizes").SetValue(UIView.GetAView(), false); UIView.GetAView().fixedHeight = 1080; }      // for pictures: the same layout, drawn with more pixels
        var ext = Ext();
        var slots = new TimeableList<BudgetEntryXml>();
        var add = slots.GetType().GetMethod("Add", All);
        foreach (var hour in hours) add.Invoke(slots, new object[] { new BudgetEntryXml { HourOfDay = hour, Value = 100 } });
        ext.SetAllBudgetMultipliersForLine(Line, Profile.Weekday, slots);
        var list = new List<TransportAsset>();
        for (int m = 0; m < models.Length; m++)
        {
            var asset = new TransportAsset { name = models[m], capacity = 30 + m * 15, count = new SimpleXmlDictionary<string, CountEntry>(), spawn_percent = new SimpleXmlDictionary<string, SpawnPercentEntry>() };
            for (int s = 0; s < hours.Length; s++) { asset.count[s.ToString()] = new CountEntry(); asset.spawn_percent[s.ToString()] = new SpawnPercentEntry { Value = percents[m, s] }; }
            list.Add(asset);
        }
        ext.SetAssetTransportListForLine(Line, list);

        var type = Tlm("WorldInfoPanels.Tabs.TLMAssetSelectorTab");
        var tab = type.GetProperty("Instance", All).GetValue(null, null);
        var main = (UIPanel)type.GetProperty("MainPanel", All).GetValue(tab, null);
        var strip = UIView.GetAView().GetComponentsInChildren<UITabstrip>().First(c => c.name == "LineConfig_Tabstrip");
        strip.selectedIndex = strip.tabs.ToList().FindIndex(t => t.name == "AssetSelection");
        type.GetMethod("RefreshSelectedAssetRows", All).Invoke(tab, null);
        var select = (UIDropDown)type.GetField("m_timeBudgetSelect", All).GetValue(tab);
        var button = (UIButton)type.GetField("m_applyToAllHoursButton", All).GetValue(tab);
        select.selectedIndex = Math.Max(0, Array.IndexOf(select.items, args.ContainsKey("hour") ? args["hour"] : "17"));

        Log("CHECK slots in the dropdown: " + string.Join(", ", select.items) + "; shown: " + select.selectedValue + "; backing index " + type.GetMethod("GetBudgetSelectedIndex", All).Invoke(null, null));
        Log("CHECK before: " + Percents());
        Log("CHECK button visible=" + button.isVisible + " enabled=" + button.isEnabled + " sprite=" + button.normalFgSprite + " in atlas=" + (button.atlas != null && button.atlas[button.normalFgSprite] != null) + " atlas=" + (button.atlas == null ? "none" : button.atlas.name) + " tooltip=" + button.tooltip);
        for (UIComponent c = main; c != null; c = c.parent) Log("CHECK parent " + Box(c));
        Log("CHECK " + Box(select)); Log("CHECK " + Box(button));
        Log("CHECK dropdown text scale=" + select.textScale + " padding=" + select.textFieldPadding + " align=" + select.horizontalAlignment);
        foreach (var c in main.GetComponentsInChildren<UIComponent>().Where(c => c != button && c != main && c.isVisible && Bounds(c).Overlaps(Bounds(button)))) Log("CHECK overlaps the button: " + Box(c));
        var top = UIView.GetAView().GetComponentsInChildren<UIComponent>().Where(c => c.isVisible && c.isInteractive && Bounds(c).Contains(Bounds(button).center)).OrderByDescending(c => c.renderOrder).Take(3).Select(c => c.name + "(" + c.GetType().Name + ")" + (c == button ? "=button" : "")).ToArray();
        Log("CHECK under the mouse at the button: " + string.Join(" > ", top));
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TLMHOURS_LOOK"))) InputTest.LookNow();      // a check inside the program's own window, pictures go to that folder
        if (args.ContainsKey("click"))
        {
            button.SimulateClick();
            Log("CHECK after: " + Percents());
            Log("CHECK tooltip after: " + button.tooltip + "; shown hour " + select.selectedValue);
            if (args.ContainsKey("then")) select.selectedIndex = Array.IndexOf(select.items, args["then"]);
            Log("CHECK rows shown for hour " + select.selectedValue + ": " + string.Join(", ", main.GetComponentsInChildren<UITextField>().Where(f => f.name == "Weg").Select(f => f.text).ToArray()));
        }
    }

    static Rect Bounds(UIComponent c) { return new Rect(c.absolutePosition.x, c.absolutePosition.y, c.width, c.height); }
    static string Box(UIComponent c) { var r = Bounds(c); return c.name + " (" + c.GetType().Name + ") x " + r.xMin + ".." + r.xMax + " y " + r.yMin + ".." + r.yMax + (c.isVisible ? "" : " HIDDEN") + (c.clipChildren ? " clips" : ""); }
    public static string Percents() { return string.Join(" | ", Ext().GetAssetTransportListForLine(Line).Select(a => a.name + ": " + string.Join(" ", hours.Select((h, s) => h + "h=" + a.spawn_percent[s.ToString()].Value).ToArray())).ToArray()); }
}
