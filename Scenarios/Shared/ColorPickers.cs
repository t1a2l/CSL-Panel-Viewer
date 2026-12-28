using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>The color picker that every color button opens. It is not among the exported panels, this one works the same way.</summary>
    static class ColorPickers
    {
        static UIColorPicker picker;

        public static void Patch()
        {
            Patcher.Before(typeof(UIColorPicker).GetMethod("UpdateHSBField", All), typeof(ColorPickers), nameof(PaintField));
        }

        /// <summary>Gives the color buttons in here their picker.</summary>
        public static void AddTo(Component top)
        {
            foreach (var field in top.GetComponentsInChildren<UIColorField>(true))
                if (field.colorPicker == null) field.colorPicker = picker ?? (picker = Make(field.atlas));
        }

        /// <summary>The game closes the picker once it loses focus. A real mouse keeps the focus; here it was lost a moment after the picker opened.
        /// A click outside still closes it.</summary>
        public static void KeepFocus()
        {
            Patcher.After(typeof(UIColorPicker).GetProperty("containsFocus", All).GetGetMethod(true), typeof(ColorPickers), nameof(HasFocus));
        }

        static void HasFocus(UIColorPicker __instance, ref bool __result)
        {
            if (!__result && __instance != null && __instance.component != null && __instance.component.isVisible) __result = true;
        }

        /// <summary>A picker that stays asleep. The color buttons only use copies of it.</summary>
        static UIColorPicker Make(UITextureAtlas atlas)
        {
            var home = new GameObject("Color picker");
            home.SetActive(false);
            home.transform.parent = UIView.GetAView().transform;

            var root = Plain(UIView.GetAView(), "ColorPicker", null);
            root.atlas = atlas;
            root.backgroundSprite = "InfoPanelBack";
            root.size = new Vector2(254f, 226f);

            var empty = new Texture2D(1, 1);
            empty.SetPixel(0, 0, Color.white);
            empty.Apply();
            var field = AddPicture(root, "HSBField", new Rect(13f, 13f, 200f, 200f), empty);
            AddPicture(root, "HueField", new Rect(223f, 13f, 18f, 200f), empty).texture = Hues();

            var slider = root.AddUIComponent<UISlider>();
            slider.name = "HueSlider";
            slider.atlas = atlas;
            slider.orientation = UIOrientation.Vertical;
            slider.size = new Vector2(18f, 200f);
            slider.relativePosition = new Vector3(223f, 13f);
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.stepSize = 0.01f;
            slider.thumbObject = AddIndicator(slider, atlas, 20f);
            var indicator = AddIndicator(field, atlas, 16f);

            root.gameObject.SetActive(false);
            var result = root.gameObject.AddComponent<UIColorPicker>();
            result.m_HSBField = field;
            result.m_HueSlider = slider;
            result.m_Indicator = indicator;
            root.transform.parent = home.transform;
            root.gameObject.SetActive(true);
            return result;
        }

        static UITextureSprite AddPicture(UIPanel parent, string name, Rect place, Texture2D picture)
        {
            var sprite = parent.AddUIComponent<UITextureSprite>();
            sprite.name = name;
            sprite.material = new Material(parent.atlas.material) { mainTexture = picture };
            sprite.texture = picture;
            sprite.size = place.size;
            sprite.relativePosition = place.position;
            return sprite;
        }

        static UISprite AddIndicator(UIComponent parent, UITextureAtlas atlas, float size)
        {
            var sprite = parent.AddUIComponent<UISprite>();
            sprite.atlas = atlas;
            sprite.spriteName = "ColorPickerIndicator";
            sprite.size = new Vector2(size, size);
            sprite.isInteractive = false;
            return sprite;
        }

        static Texture2D Hues()
        {
            const int height = 64;
            var picture = new Texture2D(1, height, TextureFormat.ARGB32, false);
            for (int y = 0; y < height; y++) picture.SetPixel(0, y, Color.HSVToRGB(y / (height - 1f), 1f, 1f));
            picture.Apply();
            return picture;
        }

        /// <summary>White to the chosen color from left to right, black at the bottom. The game does this with an effect.</summary>
        static bool PaintField(UIColorPicker __instance)
        {
            if (__instance.m_HSBField == null) return false;
            const int size = 32;
            var picture = new Texture2D(size, size, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var color = Color.Lerp(Color.white, __instance.hue, x / (size - 1f)) * (y / (size - 1f));
                    color.a = 1f;
                    picture.SetPixel(x, y, color);
                }
            picture.Apply();
            __instance.m_HSBField.texture = picture;
            return false;
        }
    }
}
