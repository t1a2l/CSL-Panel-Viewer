using ColossalFramework.UI;
using UnityEngine;

namespace ExampleMod
{
    /// <summary>A panel that needs nothing from the city, so the tool can open it without any extra code.</summary>
    public class ColorPanel : UIPanel
    {
        public override void Start()
        {
            base.Start();
            size = new Vector2(300f, 130f);
            backgroundSprite = "MenuPanel2";

            var title = AddUIComponent<UILabel>();
            title.text = "Pick a color";
            title.relativePosition = new Vector3(100f, 12f);

            Color32[] colors = { new Color32(200, 60, 50, 255), new Color32(230, 170, 40, 255), new Color32(70, 150, 60, 255), new Color32(60, 120, 200, 255) };
            for (int i = 0; i < colors.Length; i++)
            {
                var box = AddUIComponent<UISlicedSprite>();
                box.spriteName = "GenericPanelWhite";
                box.color = colors[i];
                box.size = new Vector2(55f, 50f);
                box.relativePosition = new Vector3(20f + i * 68f, 60f);
            }
        }
    }
}
