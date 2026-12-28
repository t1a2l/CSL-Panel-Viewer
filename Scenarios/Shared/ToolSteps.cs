using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>In the game the simulation thread lets the tool in use look where the mouse is.
    /// There is no simulation here, so this does it for each picture.</summary>
    class ToolSteps : MonoBehaviour
    {
        static readonly FieldInfo isInsideUI = Field(typeof(ToolController), "m_isInsideUI");
        static readonly FieldInfo hasInputFocus = Field(typeof(ToolController), "m_hasInputFocus");

        readonly HashSet<string> logged = new HashSet<string>();

        void Update()
        {
            var tools = ToolsModifierControl.toolController;
            if (tools == null) return;
            var mouse = Input.mousePosition;
            bool outside = mouse.x < 0 || mouse.y < 0 || mouse.x > Screen.width || mouse.y > Screen.height;
            isInsideUI.SetValue(tools, UIView.IsInsideUI() || outside);
            hasInputFocus.SetValue(tools, UIView.HasInputFocus());
        }

        void LateUpdate()
        {
            var tools = ToolsModifierControl.toolController;
            var tool = tools == null ? null : tools.CurrentTool;
            if (tool == null || !tool.isActiveAndEnabled || !Singleton<LoadingManager>.instance.m_loadingComplete) return;
            var eye = Camera.main;
            if (eye != null)
            {
                // the signs that a tool draws get their size from this
                var simulation = Singleton<SimulationManager>.instance;
                simulation.m_simulationView.m_position = eye.transform.position;
                simulation.m_simulationView.m_direction = eye.transform.forward;
            }
            try
            {
                tool.SimulationStep();
            }
            catch (Exception e)
            {
                if (logged.Add(tool.GetType().Name + e.GetType().Name)) Log("the step of " + tool.GetType().Name + " failed: " + e);
            }
        }
    }
}
