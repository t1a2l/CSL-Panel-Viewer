using System;
using System.Collections;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Opens the panels of your mod in an empty fake city. The values come from panels.json and the Live panel window.
    /// A panel that shows a building needs a fake one first: see Scenarios/Example/Scenario.cs.</summary>
    public static class Scenario
    {
        public static IEnumerator Run(UIView view, Func<string, UIComponent> load, string argText)
        {
            var args = Args(argText);
            City();
            PatchGame();
            UseGameAtlas(view, load);

            // "class=MyMod.MyPanel" opens a panel that can be made without any data
            yield return OpenClass(view, args["class"]);
        }
    }
}
