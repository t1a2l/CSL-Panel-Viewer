using System;
using System.Collections;
using ColossalFramework.UI;
using ExampleMod;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Opens the panels of the example mod. The tool calls Run with the values from the Live panel window,
    /// for example "panel=storage;name=My warehouse;fill=65;trucks=12". The last component it returns is the panel.</summary>
    public static class Scenario
    {
        public static IEnumerator Run(UIView view, Func<string, UIComponent> load, string argText)
        {
            var args = Args(argText);
            City();
            PatchGame();
            UseGameAtlas(view, load);

            if (args.ContainsKey("class"))
            {
                yield return OpenClass(view, args["class"]);
                yield break;
            }

            // a fake warehouse with the stock and trucks from the window
            ref Building building = ref AddBuilding<WarehouseAI>(1, args["name"], ItemClass.Service.PlayerIndustry, out var warehouse);
            warehouse.m_storageCapacity = 400000;
            warehouse.m_truckCount = int.Parse(args["trucks"]);
            building.m_customBuffer1 = (ushort)(warehouse.m_storageCapacity / 100 * int.Parse(args["fill"]) / 100);

            var panel = (StoragePanel)view.AddUIComponent(typeof(StoragePanel));
            panel.BuildingId = 1;
            panel.relativePosition = new Vector3(100f, 140f);
            yield return null;      // the panel's Start runs here
            yield return panel;
        }
    }
}
