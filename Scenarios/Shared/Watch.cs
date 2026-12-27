using System;
using System.Linq;
using System.Reflection;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLScenario
{
    /// <summary>For tests, on when the environment variable CSLWATCH is set: writes down what the mouse and the keys do, and where a few things are on the screen.</summary>
    public class Watch : MonoBehaviour
    {
        string last; float next;
        const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static Type tmpe;
        public static void Start_(UIView view) { if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CSLWATCH"))) view.gameObject.AddComponent<Watch>(); }

        void Update()
        {
            var over = UIInput.hoveredComponent; var focus = UIView.activeComponent; var tc = ToolsModifierControl.toolController;
            if (tmpe == null) tmpe = AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "TrafficManager").Select(a => a.GetType("TrafficManager.UI.TrafficManagerTool")).FirstOrDefault();
            string road = tmpe == null ? "" : " node " + tmpe.GetField("HoveredNodeId", All).GetValue(null) + " segment " + tmpe.GetField("HoveredSegmentId", All).GetValue(null);
            string now = "over " + Path(over) + " inside " + UIView.IsInsideUI() + " focus " + Path(focus) + " tool " + (tc == null || tc.CurrentTool == null ? "-" : tc.CurrentTool.GetType().Name + (tc.CurrentTool.isActiveAndEnabled ? "" : " (off)"))
                + " modal " + UIView.ModalInputCount() + " cursor " + Cursor.visible + road;
            var t0 = tc == null ? null : tc.CurrentTool as DefaultTool; Func<string, object> f = n => typeof(DefaultTool).GetField(n, All).GetValue(t0);
            string ray = t0 == null ? "" : " ray " + f("m_mouseRay") + " length " + f("m_mouseRayLength") + " at " + f("m_mousePosition") + " main " + Camera.main + " far " + (Camera.main == null ? 0 : Camera.main.farClipPlane) + " cameras " + string.Join(",", Camera.allCameras.Select(c => c.name + ":" + c.tag).ToArray()) + " loaded " + ColossalFramework.Singleton<LoadingManager>.instance.m_loadingComplete;
            string keys = ""; foreach (KeyCode k in Enum.GetValues(typeof(KeyCode))) if ((int)k < 330 && Input.GetKeyDown(k)) keys += " " + k;
            if (now != last || keys != "") Fake.Log("watch " + Input.mousePosition + (keys == "" ? "" : " KEYS" + keys + (Input.GetKey(KeyCode.LeftControl) ? " with ctrl" : "")) + (keys == "" ? "" : ray) + " " + now);
            last = now;
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            foreach (var b in GetComponentsInChildren<UIButton>()) if (b.name.StartsWith("TMPE_MainMenuButton_") && b.isVisible) { var c = b.GetUIView().uiCamera.WorldToScreenPoint(b.center == Vector3.zero ? b.transform.position : b.center); Fake.Log("spot " + b.name.Substring(20) + " " + (int)c.x + " " + (int)(Screen.height - c.y)); }
            var eye = Camera.main; if (tmpe != null && eye != null) { var j = eye.WorldToScreenPoint(Samples.JunctionPosition); Fake.Log("spot Junction " + (int)j.x + " " + (int)(Screen.height - j.y)); }
        }

        static string Path(UIComponent c) { var s = "-"; for (int i = 0; c != null && i < 4; i++) { s = (i == 0 ? "" : s + " < ") + c.name + "(" + c.GetType().Name + ")"; c = c.parent; } return s; }
    }
}
