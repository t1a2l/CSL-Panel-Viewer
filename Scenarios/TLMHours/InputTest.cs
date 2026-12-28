using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

/// <summary>Checks clicks and typing without touching the PC's mouse: a mouse of its own goes into the game's UIInput, which finds what is under it and sends the clicks as usual.
/// Keys are posted to the window of the view, so they arrive as from the keyboard. Start with test=Tlm or test=Name (see TlmSamples.cs).</summary>
public class InputTest : MonoBehaviour, IInputTranslator
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);

    Vector2 mouse; int down = -1, up = -1; IntPtr window; static string what; int errors, failed;
    public bool GetKeyDown(KeyCode key) { return Input.GetKeyDown(key); }
    public bool GetKeyUp(KeyCode key) { return Input.GetKeyUp(key); }
    public float GetAxis(string axis) { return 0f; }
    public Vector2 GetMousePosition() { return mouse; }
    public bool GetMouseButton(int b) { return b == 0 && down >= 0 && Time.frameCount >= down && (up < 0 || Time.frameCount < up); }
    public bool GetMouseButtonDown(int b) { return b == 0 && Time.frameCount == down; }
    public bool GetMouseButtonUp(int b) { return b == 0 && Time.frameCount == up; }

    public static void Tlm() { TlmHours.Show(); Begin("Tlm"); }
    /// What the budget tab and the opened hour list show, without changing anything.
    public static void Look() { TlmHours.Show(); LookNow(); }
    public static void LookNow() { Begin("Look"); }
    public static void Name() { Begin("Name"); }
    static void Begin(string steps) { what = steps; UIView.GetAView().gameObject.AddComponent<InputTest>(); }

    void Start()
    {
        for (var w = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "UnityWndClass", null); w != IntPtr.Zero; w = FindWindowEx(IntPtr.Zero, w, "UnityWndClass", null)) { uint p; GetWindowThreadProcessId(w, out p); if (p == GetCurrentProcessId()) window = w; }
        Application.logMessageReceived += (text, stack, type) => { if (type == LogType.Exception || type == LogType.Error) { errors++; if (errors < 6) Log("TEST error: " + text + " " + stack.Split('\n')[0]); } };
        StartCoroutine(Go());
    }

    IEnumerator Go()
    {
        yield return new WaitForSeconds(2f);
        FindObjectOfType<UIInput>().inputTranslator = this;
        errors = 0;
        yield return StartCoroutine(what + "_");
        Log("TEST done: failed " + failed + ", errors while testing " + errors);
        var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-testShot"); if (i < 0) yield break;      // in the program's own window the view stays open
        yield return new WaitForEndOfFrame();
        if (i > 0) { var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); t.Apply(); System.IO.File.WriteAllBytes(args[i + 1], t.EncodeToPNG()); }
        System.Diagnostics.Process.GetCurrentProcess().Kill();
    }

    void Check(string name, object got, object want) { bool ok = Equals("" + got, "" + want); if (!ok) failed++; Log("TEST " + (ok ? "ok   " : "FAIL ") + name + ": " + got + (ok ? "" : ", expected " + want)); }

    IEnumerator Click(UIComponent c, float x = -1f, float y = -1f)
    {
        var view = c.GetUIView(); float k = Screen.height / view.GetScreenResolution().y; var at = c.absolutePosition;
        mouse = new Vector2((at.x + (x < 0 ? c.width / 2f : x)) * k, Screen.height - (at.y + (y < 0 ? c.height / 2f : y)) * k);
        for (int i = 0; i < 4; i++) yield return null;
        var over = UIInput.hoveredComponent; Log("TEST mouse over " + (over == null ? "nothing" : over.name + " (" + over.GetType().Name + ")"));
        down = Time.frameCount + 1; up = down + 3;
        for (int i = 0; i < 9; i++) yield return null;
    }

    IEnumerator Key(int vk)
    {
        var scan = MapVirtualKey((uint)vk, 0) << 16 | 1u;
        PostMessage(window, 0x100, (IntPtr)vk, (IntPtr)(int)scan); yield return null; yield return null;
        PostMessage(window, 0x101, (IntPtr)vk, (IntPtr)(int)(scan | 0xC0000000u)); yield return null; yield return null;
    }

    IEnumerator Type(UITextField field, string text, bool enter)
    {
        yield return StartCoroutine(Click(field));
        Check("the field has the keyboard", field.hasFocus, true);
        yield return StartCoroutine(Key(0x23));      // End
        for (int i = field.text.Length; i > 0; i--) yield return StartCoroutine(Key(8));
        foreach (var c in text) yield return StartCoroutine(Key(char.ToUpper(c)));
        Check("text while typing", field.text.ToLower(), text.ToLower());
        if (enter) yield return StartCoroutine(Key(13));
        for (int i = 0; i < 6; i++) yield return null;
    }

    void Siblings(UIComponent list, UIComponent select)
    {
        var kids = (System.Collections.IEnumerable)typeof(UIComponent).GetField("m_ChildComponents", All).GetValue(list.parent); int n = 0;
        foreach (UIComponent c in kids) { n++; if (c == null) Log("TEST   child " + n + " gone"); else if (c.isVisible || c == list) Log("TEST   child " + n + " z " + c.zOrder + " order " + c.renderOrder + " " + c.name + " id " + c.GetInstanceID() + " parent ok " + (c.parent == list.parent)); }
        var chain = new System.Collections.Generic.List<UIComponent>(); for (var c = select; c != null; c = c.parent) chain.Add(c);
        foreach (var owner in Resources.FindObjectsOfTypeAll<UIComponent>())
        {
            var own = (System.Collections.IEnumerable)typeof(UIComponent).GetField("m_ChildComponents", All).GetValue(owner); if (own == null) continue;
            foreach (UIComponent c in own) if (c != null && chain.Contains(c) && c.parent != owner) Log("TEST   ALSO LISTED: " + c.name + " under " + owner.name + " (" + owner.GetType().Name + ", id " + owner.GetInstanceID() + ") order " + owner.renderOrder + ", real parent " + (c.parent == null ? "-" : c.parent.name + " id " + c.parent.GetInstanceID()) + ", unity parent " + (c.transform.parent == null ? "-" : c.transform.parent.name) + ", owner's parent " + (owner.transform.parent == null ? "-" : owner.transform.parent.name));
        }
        Log("TEST   children " + n + ", parent " + list.parent.name + " order " + list.parent.renderOrder + ", list enabled " + list.enabled + " in transform " + (list.transform.parent == list.parent.transform));
    }

    void Where(UIListBox list, int index)
    {
        var all = UIView.GetAView().GetComponentsInChildren<UIListBox>().Where(l => l.isVisible).Select(l => l.name).ToArray();
        Log("TEST lists: " + string.Join(", ", all) + "; list " + list.absolutePosition + " " + list.size + " row " + list.itemHeight + " z " + list.zOrder + " order " + list.renderOrder + " parent " + list.parent.name);
        var at = list.absolutePosition + new Vector3(list.width / 2f, list.listPadding.top + list.itemHeight * (index + 0.5f));
        foreach (var c in UIView.GetAView().GetComponentsInChildren<UIComponent>().Where(c => c.isVisible && c.isInteractive && new Rect(c.absolutePosition.x, c.absolutePosition.y, c.width, c.height).Contains(at)).OrderByDescending(c => c.renderOrder).Take(9))
            Log("TEST   order " + c.renderOrder + " z " + c.zOrder + " " + c.name + " (" + c.GetType().Name + ") in " + (c.parent == null ? "-" : c.parent.name));
    }

    IEnumerator Pick(UIDropDown select, string item)
    {
        yield return StartCoroutine(Click(select));
        var list = UIView.GetAView().GetComponentsInChildren<UIListBox>().FirstOrDefault(l => l.isVisible);
        Check("the list of hours is open", list != null, true);
        if (list == null) yield break;
        Where(list, Array.IndexOf(select.items, item));
        Siblings(list, select);
        yield return StartCoroutine(Click(list, -1f, list.listPadding.top + list.itemHeight * (Array.IndexOf(select.items, item) + 0.5f)));
        for (int i = 0; i < 6; i++) yield return null;
        Check("hour after picking", select.selectedValue, item);
    }

    IEnumerator Tlm_()
    {
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("TransportLinesManager.WorldInfoPanels.Tabs.TLMAssetSelectorTab")).First(t => t != null);
        var tab = type.GetProperty("Instance", All).GetValue(null, null); var main = (UIPanel)type.GetProperty("MainPanel", All).GetValue(tab, null);
        var select = (UIDropDown)type.GetField("m_timeBudgetSelect", All).GetValue(tab); var button = (UIButton)type.GetField("m_applyToAllHoursButton", All).GetValue(tab);
        Func<string, UITextField> row = n => main.GetComponentsInChildren<UITextField>().Where(f => f.name == n && f.isVisible).OrderBy(f => f.absolutePosition.y).First();
        Func<string> weights = () => string.Join(" ", main.GetComponentsInChildren<UITextField>().Where(f => f.name == "Weg" && f.isVisible).OrderBy(f => f.absolutePosition.y).Select(f => f.text).ToArray());
        Check("start", weights(), "40 90 60");
        yield return StartCoroutine(Pick(select, "8")); Check("percents at 8", weights(), "70 55 35");
        yield return StartCoroutine(Pick(select, "17")); Check("percents at 17", weights(), "40 90 60");
        yield return StartCoroutine(Type(row("Weg"), "33", true)); Check("percent after Enter", weights(), "33 90 60"); Log("TEST saved " + TlmHours.Percents());
        yield return StartCoroutine(Type(row("Cap"), "44", true)); Check("capacity after Enter", row("Cap").text, "44");
        yield return StartCoroutine(Type(row("Weg"), "25", false));      // no Enter: the button has to take the value that is still being typed
        yield return StartCoroutine(Click(button)); Log("TEST saved " + TlmHours.Percents());
        Check("saved for all hours", TlmHours.Percents(), "Regular Bus: 0h=25 17h=25 8h=25 | Articulated Bus: 0h=90 17h=90 8h=90 | Electric Bus: 0h=60 17h=60 8h=60");
        yield return StartCoroutine(Pick(select, "0")); Check("percents at 0", weights(), "25 90 60");
        yield return StartCoroutine(Pick(select, "8")); Check("percents at 8", weights(), "25 90 60");
        yield return StartCoroutine(AddHour(select));
        yield return StartCoroutine(Click(main.GetComponentsInChildren<UILabel>().First(l => l.name == "AssetName" && l.isVisible)));      // leaves the mouse on a bus, for its preview
        for (int i = 0; i < 20; i++) yield return null;
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-testShot"); var folder = i > 0 ? System.IO.Path.GetDirectoryName(args[i + 1]) : Environment.GetEnvironmentVariable("TLMHOURS_LOOK");
        var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); t.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name), t.EncodeToPNG());
    }

    static string Rows()
    {
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("TransportLinesManager.WorldInfoPanels.Components.UVMBudgetEditorLine")).First(t => t != null);
        var rows = UIView.GetAView().GetComponentsInChildren(type).Cast<Component>().Where(c => c.GetComponent<UIComponent>().isVisible).OrderBy(c => c.GetComponent<UIComponent>().absolutePosition.y).ToArray();
        return rows.Length + " rows: " + string.Join(" | ", rows.Select(c => string.Join("/", c.GetComponentsInChildren<UIComponent>().Where(x => x.isVisible).Select(x => x is UITextField ? ((UITextField)x).text : x is UILabel ? ((UILabel)x).text : null).Where(x => !string.IsNullOrEmpty(x)).ToArray())).ToArray());
    }

    IEnumerator Look_()
    {
        var strip = UIView.GetAView().GetComponentsInChildren<UITabstrip>().First(c => c.name == "LineConfig_Tabstrip"); var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("TransportLinesManager.WorldInfoPanels.Tabs.TLMAssetSelectorTab")).First(t => t != null);
        var select = (UIDropDown)type.GetField("m_timeBudgetSelect", All).GetValue(null);
        for (int round = 1; round < 3; round++)
        {
            yield return StartCoroutine(Click(strip.tabs.First(b => b.name == "Budget"))); yield return new WaitForSeconds(0.5f);
            Log("TEST round " + round + " budget tab " + Rows()); if (round == 1) yield return StartCoroutine(Shot("look-budget.png"));
            yield return StartCoroutine(Click(strip.tabs.First(b => b.name == "AssetSelection"))); yield return new WaitForSeconds(0.5f);
            Log("TEST round " + round + " hour list " + string.Join(" ", select.items));
        }
        yield return StartCoroutine(Click(select)); yield return StartCoroutine(Shot("look-dropdown.png"));
    }

    /// Adds an hour on the budget tab with its own + button, then looks for it in the hour list of the vehicle tab.
    IEnumerator AddHour(UIDropDown select)
    {
        var strip = UIView.GetAView().GetComponentsInChildren<UITabstrip>().First(c => c.name == "LineConfig_Tabstrip");
        Log("TEST tabs: " + string.Join(", ", strip.tabs.Select(b => b.name + (b.isVisible ? "" : " (hidden)")).ToArray()));
        Check("hours before adding", string.Join(" ", select.items), "0 8 17");
        yield return StartCoroutine(Click(strip.tabs.First(b => b.name.Contains("Budget"))));
        var add = UIView.GetAView().GetComponentsInChildren<UIButton>().FirstOrDefault(b => b.name == "RegenName" && b.isVisible);
        Check("the + button is there", add != null, true); if (add == null) yield break;
        yield return StartCoroutine(Click(add));
        for (int i = 0; i < 20; i++) yield return null;
        yield return StartCoroutine(Click(strip.tabs.First(b => b.name == "AssetSelection")));
        for (int i = 0; i < 20; i++) yield return null;
        Check("hours after adding one", string.Join(" ", select.items), "0 1 8 17");
        yield return StartCoroutine(Pick(select, "1"));
    }

    IEnumerator Name_()
    {
        var field = UIView.GetAView().GetComponentsInChildren<UITextField>().First(f => f.isVisible && f.isEnabled); Log("TEST field " + field.name + " = " + field.text);
        yield return StartCoroutine(Type(field, "abc", true)); Check("name after Enter", field.text.ToLower(), "abc");
    }
}
