using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLScenario
{
    /// <summary>The colored bars of the info views. The game draws them with its own effects, here they are small pictures.</summary>
    class ColorBars : MonoBehaviour
    {
        const int Width = 64;

        /// <summary>The two or three colors that the game gave to the material of a bar.</summary>
        static readonly Dictionary<Material, Color[]> colorsOf = new Dictionary<Material, Color[]>();
        static bool changed;

        public static void Patch()
        {
            Patcher.Before(typeof(Material).GetMethod("SetColor", new[] { typeof(string), typeof(Color) }), typeof(ColorBars), nameof(ColorSet));
        }

        public static Texture2D Picture(params Color[] colors)
        {
            var picture = new Texture2D(Width, 1, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
            bool two = colors[2].a == 0f;      // the third color was never set
            for (int x = 0; x < Width; x++)
            {
                float at = x / (Width - 1f);
                if (two) picture.SetPixel(x, 0, Color.Lerp(colors[0], colors[1], at));
                else picture.SetPixel(x, 0, at < 0.5f ? Color.Lerp(colors[0], colors[1], at * 2f) : Color.Lerp(colors[1], colors[2], at * 2f - 1f));
            }
            picture.Apply();
            return picture;
        }

        static void ColorSet(Material __instance, string name, Color value)
        {
            int index = name == "_ColorA" ? 0 : name == "_ColorB" ? 1 : name == "_ColorC" ? 2 : -1;
            if (index < 0) return;
            if (!colorsOf.TryGetValue(__instance, out var colors)) colorsOf[__instance] = colors = new Color[3];
            value.a = 1f;
            colors[index] = value;
            changed = true;
        }

        void LateUpdate()
        {
            if (!changed) return;
            changed = false;
            var material = Fake.Field(typeof(UITextureSprite), "m_RenderMaterial");
            foreach (var sprite in Resources.FindObjectsOfTypeAll<UITextureSprite>())
                if (material.GetValue(sprite) is Material drawn && drawn != null && colorsOf.TryGetValue(drawn, out var colors))
                    sprite.texture = Picture(colors);
        }
    }
}
