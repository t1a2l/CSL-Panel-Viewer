#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework.UI;
using HarmonyLib;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>The game's sprite sheets, which are loaded when a panel asks for them.</summary>
    public static class GameAtlases
    {
        private static readonly Dictionary<string, UITextureAtlas> loaded = new Dictionary<string, UITextureAtlas>();

        /// <summary>Returns null when Setup has not written a sheet with this name.</summary>
        public static UITextureAtlas Get(string folder, string name)
        {
            UITextureAtlas atlas;
            if (loaded.TryGetValue(name, out atlas) && atlas != null) return atlas;

            string picture = Path.Combine(folder, name == "Ingame" ? "atlas0.png" : "atlases/" + name + ".png");
            string list = Path.Combine(folder, "atlases/" + name + ".txt");
            if (!File.Exists(picture) || !File.Exists(list)) return null;

            Texture2D texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(picture));
            atlas = Create(name, texture);
            foreach (string line in File.ReadAllLines(list))
            {
                string[] parts = line.Split('\t');
                AddSprite(atlas, texture, parts[0], ValueParser.Rect(parts[1]), ValueParser.RectOffset(parts[2]));
            }
            loaded[name] = atlas;
            return atlas;
        }

        /// <summary>An atlas without sprites.</summary>
        public static UITextureAtlas Create(string name, Texture2D texture)
        {
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            UITextureAtlas atlas = ScriptableObject.CreateInstance<UITextureAtlas>();
            atlas.name = name;
            atlas.material = new Material(UIEnvironment.Instance.DefaultAtlas.material);
            atlas.material.mainTexture = texture;
            return atlas;
        }

        /// <param name="region">Where the sprite is in the texture, in parts of its size.</param>
        public static void AddSprite(UITextureAtlas atlas, Texture2D texture, string name, Rect region, RectOffset border)
        {
            UITextureAtlas.SpriteInfo sprite = new UITextureAtlas.SpriteInfo { name = name, region = region, border = border };
            sprite.texture = SpritePictures.CreatePlaceholder(texture, region);
            atlas.sprites.Add(sprite);
        }
    }

    /// <summary>
    /// The game asks a sprite's own picture only for its size, so the sprites start with an empty one of the right size. A mod that builds
    /// its own atlas out of them, the way many do, asks for the real picture. It is cut out of the atlas then.
    /// </summary>
    public static class SpritePictures
    {
        private struct Source
        {
            public Texture2D Atlas;
            public Rect Region;
        }

        private static readonly Dictionary<Texture2D, Source> placeholders = new Dictionary<Texture2D, Source>();
        private static bool patched;

        public static Texture2D CreatePlaceholder(Texture2D atlas, Rect region)
        {
            Patch();
            int width = Mathf.Max(1, Mathf.RoundToInt(region.width * atlas.width));
            int height = Mathf.Max(1, Mathf.RoundToInt(region.height * atlas.height));
            Texture2D placeholder = new Texture2D(width, height, TextureFormat.Alpha8, false);
            placeholders[placeholder] = new Source { Atlas = atlas, Region = region };
            return placeholder;
        }

        private static void Patch()
        {
            if (patched) return;
            patched = true;
            MethodInfo getter = typeof(UITextureAtlas.SpriteInfo).GetProperty("texture").GetGetMethod();
            HarmonyMethod postfix = new HarmonyMethod(typeof(SpritePictures).GetMethod("GivePicture", Members.OfClass));
            new Harmony("CSLHarness.SpritePictures").Patch(getter, postfix: postfix);
        }

        private static void GivePicture(UITextureAtlas.SpriteInfo __instance, ref Texture2D __result)
        {
            Source source;
            if (__result == null || !placeholders.TryGetValue(__result, out source)) return;
            placeholders.Remove(__result);
            try
            {
                Texture2D picture = CutOut(source, Mathf.Max(1, __result.width), Mathf.Max(1, __result.height));
                __instance.texture = picture;
                __result = picture;
            }
            catch (Exception e)
            {
                HarnessLog.Add("The picture of the sprite " + __instance.name + " stays empty: " + e.Message);
            }
        }

        private static Texture2D CutOut(Source source, int width, int height)
        {
            int x = Mathf.RoundToInt(source.Region.x * source.Atlas.width);
            int y = Mathf.RoundToInt(source.Region.y * source.Atlas.height);
            int insideWidth = Mathf.Min(width, source.Atlas.width - x);
            int insideHeight = Mathf.Min(height, source.Atlas.height - y);
            Texture2D picture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            picture.SetPixels(source.Atlas.GetPixels(x, y, insideWidth, insideHeight));
            picture.Apply();
            return picture;
        }
    }
}
#endif
