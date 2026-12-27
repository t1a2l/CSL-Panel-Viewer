#if CSL_PRESENT
using System.Collections;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLHarness
{
    public sealed class ImportedUIDiagnostics : MonoBehaviour
    {
        public static void Run(UIComponent root)
        {
            ImportedUIDiagnostics diagnostics =
                root.gameObject.AddComponent<ImportedUIDiagnostics>();

            diagnostics.StartCoroutine(diagnostics.Capture(root));
        }

        private IEnumerator Capture(UIComponent root)
        {
            Dump(root, "Immediately after import");

            yield return null;
            yield return new WaitForEndOfFrame();

            Dump(root, "After initialization and rendering");

            Destroy(this);
        }

        private static void Dump(UIComponent root, string stage)
        {
            UIComponent[] components =
                root.GetComponentsInChildren<UIComponent>(true);

            Debug.Log(
                "[UI XML Diagnostics] " + stage +
                " root=" + root.gameObject.name +
                " count=" + components.Length);

            foreach (UIComponent component in components)
            {
                string objectName = component.gameObject.name;

                if (component != root &&
                    objectName != "Caption" &&
                    objectName != "Close" &&
                    objectName != "Diagram" &&
                    objectName != "ProductionBar" &&
                    objectName != "IncomeExpensesSection")
                {
                    continue;
                }

                Transform t = component.transform;

                Debug.Log(
                    "[UI XML Control] " + stage +
                    " | object=" + objectName +
                    " | type=" + component.GetType().Name +
                    " | parent=" +
                    (t.parent == null ? "(none)" : t.parent.name) +
                    " | size=" + component.size.ToString("F3") +
                    " | pivot=" + component.pivot +
                    " | anchor=" + component.anchor +
                    " | localPosition=" + t.localPosition.ToString("F6") +
                    " | localScale=" + t.localScale.ToString("F6") +
                    " | lossyScale=" + t.lossyScale.ToString("F6") +
                    " | rotation=" + t.localRotation.ToString("F6"));
            }
        }
    }
}
#endif