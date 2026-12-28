using System;
using System.Collections.Generic;
using System.Linq;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLScenario
{
    /// <summary>For tests with a real mouse, on when the environment variable CSLWATCH is set: logs what the mouse is over, what has the keyboard,
    /// and the keys that are pressed.</summary>
    public class Watch : MonoBehaviour
    {
        string last;

        public static void StartIfAsked(UIView view)
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CSLWATCH"))) view.gameObject.AddComponent<Watch>();
        }

        void Update()
        {
            var keys = PressedKeys();
            var now = State();
            if (now == last && keys.Length == 0) return;
            last = now;
            Fake.Log("watch " + Input.mousePosition + (keys.Length == 0 ? "" : " KEYS " + keys) + " " + now);
        }

        static string PressedKeys()
        {
            var pressed = Enum.GetValues(typeof(KeyCode)).Cast<KeyCode>().Where(k => k < KeyCode.JoystickButton0 && Input.GetKeyDown(k));
            return string.Join(" ", pressed.Select(k => k.ToString()).ToArray());
        }

        static string State()
        {
            var tools = ToolsModifierControl.toolController;
            var tool = tools == null ? null : tools.CurrentTool;
            var toolName = tool == null ? "-" : tool.GetType().Name + (tool.isActiveAndEnabled ? "" : " (off)");
            return "over " + PathOf(UIInput.hoveredComponent) + " inside " + UIView.IsInsideUI() + " focus " + PathOf(UIView.activeComponent)
                + " tool " + toolName + " modal " + UIView.ModalInputCount() + " cursor " + Cursor.visible;
        }

        /// <summary>The component and up to three that it is in.</summary>
        static string PathOf(UIComponent component)
        {
            var names = new List<string>();
            for (var c = component; c != null && names.Count < 4; c = c.parent) names.Add(c.name + "(" + c.GetType().Name + ")");
            return names.Count == 0 ? "-" : string.Join(" < ", names.ToArray());
        }
    }
}
