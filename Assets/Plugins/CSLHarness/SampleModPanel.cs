#if CSL_PRESENT
using ColossalFramework.UI;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// A sample of the pattern most Cities: Skylines mods use for in-game UI:
    /// a UIPanel subclass added to the UIView, which builds its children in Start().
    /// Copy this into your mod to try your own layouts here first.
    /// </summary>
    public class SampleModPanel : UIPanel
    {
        private int clicks;
        private UILabel counter;

        public static void Spawn()
        {
            UIEnvironment env = UIEnvironment.Instance;

            if (env == null || env.View == null)
            {
                Debug.LogError("[Harness] Sample panel: environment or UIView is missing.");
                return;
            }

            Debug.Log("[Harness] Sample panel: Spawn called.");

            UIComponent panel = env.View.AddUIComponent(typeof(SampleModPanel));

            Debug.Log("[Harness] Sample panel: AddUIComponent returned " + (panel == null ? "null" : panel.GetType().FullName));
        }

        public override void Start()
        {
            Debug.Log("[Harness] Sample panel: Start entered.");

            base.Start();

            UIEnvironment env = UIEnvironment.Instance;

            name = "SampleModPanel";
            atlas = env.DefaultAtlas;
            backgroundSprite = UIEnvironment.SpritePanel;

            Vector2 panelSize = new Vector2(360f, 220f);
            size = panelSize;

            Vector2 resolution = env.ScreenResolution;

            relativePosition = new Vector3(Mathf.Max(0f, (resolution.x - panelSize.x) * 0.5f), Mathf.Max(70f, (resolution.y - panelSize.y) * 0.5f));

            // Title bar
            UIPanel bar = AddUIComponent<UIPanel>();
            bar.atlas = env.DefaultAtlas;
            bar.backgroundSprite = UIEnvironment.SpriteTitle;
            bar.size = new Vector2(panelSize.x, 36f);
            bar.relativePosition = Vector3.zero;

            UIDragHandle drag = bar.AddUIComponent<UIDragHandle>();
            drag.target = this;
            drag.size = bar.size;
            drag.relativePosition = Vector3.zero;

            UILabel title = env.CreateLabel(bar, "Sample mod panel");
            title.relativePosition = new Vector3(12f, 9f);

            UIButton close = env.CreateButton(bar, "X", new Vector2(28f, 28f));
            close.relativePosition = new Vector3(panelSize.x - 34f, 4f);

            close.eventClick += delegate (UIComponent component, UIMouseEventParameter parameter)
            {
                Destroy(gameObject);
            };

            // Content area
            UIPanel content = AddUIComponent<UIPanel>();
            content.atlas = env.DefaultAtlas;
            content.backgroundSprite = UIEnvironment.SpriteStub;
            content.size = new Vector2(panelSize.x - 24f, panelSize.y - 56f);
            content.relativePosition = new Vector3(12f, 46f);
            content.autoLayout = true;
            content.autoLayoutDirection = LayoutDirection.Vertical;
            content.autoLayoutPadding = new RectOffset(0, 0, 0, 8);
            content.clipChildren = true;

            counter = env.CreateLabel(content, "Clicked 0 times");
            counter.relativePosition = new Vector3(4f, 10f);

            UIButton click = env.CreateButton(content, "Click me", new Vector2(150f, 34f));

            click.relativePosition = new Vector3(4f, 40f);

            click.eventClick += delegate (UIComponent component, UIMouseEventParameter parameter)
            {
                clicks++;
                counter.text = "Clicked " + clicks + (clicks == 1 ? " time" : " times");
            };

            Debug.Log(
                "[Harness] Sample panel: build complete." +
                " active=" + gameObject.activeInHierarchy +
                " enabled=" + enabled +
                " visible=" + isVisible +
                " size=" + size +
                " relativePosition=" + relativePosition +
                " worldPosition=" + transform.position +
                " scale=" + transform.lossyScale);

            if (env.UICamera != null)
            {
                Debug.Log("[Harness] Sample panel: pivot viewport position=" + env.UICamera.WorldToViewportPoint(transform.position));
            }

            StartCoroutine(LogRenderDiagnostics());
        }

        public System.Collections.IEnumerator LogRenderDiagnostics()
        {
            // Let UIView finish several LateUpdate/render cycles.
            yield return null;
            yield return null;
            yield return null;

            UIEnvironment env = UIEnvironment.Instance;

            if (env == null || env.View == null)
            {
                Debug.LogError("[Harness] Render diagnostic: UIView missing.");
                yield break;
            }

            UIView view = env.View;

            Debug.Log(
                "[Harness] Sample background:" +
                " sprite=" + backgroundSprite +
                " found=" + (atlas != null && atlas[backgroundSprite] != null) +
                " opacity=" + opacity +
                " color=" + color);

            MeshFilter[] filters = view.GetComponentsInChildren<MeshFilter>(true);

            Debug.Log("[Harness] UIView mesh filters: " + filters.Length);

            foreach (MeshFilter filter in filters)
            {
                Mesh mesh = filter.sharedMesh;
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();

                Debug.Log(
                    "[Harness] UI mesh:" +
                    " object=" + filter.gameObject.name +
                    " active=" + filter.gameObject.activeInHierarchy +
                    " layer=" + filter.gameObject.layer +
                    " vertices=" + (mesh == null ? 0 : mesh.vertexCount) +
                    " submeshes=" + (mesh == null ? 0 : mesh.subMeshCount) +
                    " bounds=" + (mesh == null ? "(none)" : mesh.bounds.ToString()) +
                    " renderer=" + (renderer == null ? "(missing)" :
                        "enabled=" + renderer.enabled +
                        " worldBounds=" + renderer.bounds));

                if (renderer == null)
                    continue;

                Material[] materials = renderer.sharedMaterials;

                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];

                    Debug.Log(
                        "[Harness] UI mesh material [" + i + "]:" +
                        " name=" + (material == null ? "(null)" : material.name) +
                        " shader=" +
                        (material == null || material.shader == null
                            ? "(null)"
                            : material.shader.name) +
                        " texture=" +
                        (material == null || material.mainTexture == null
                            ? "(null)"
                            : material.mainTexture.name));
                }
            }
        }
    }
}
#endif
