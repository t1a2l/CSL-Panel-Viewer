using System;
using System.Linq;
using System.Reflection;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Makes the sprites that mods add show up as in the game.</summary>
    static class Atlases
    {
        public static void Patch()
        {
            Patcher.After(typeof(UITextureAtlas).GetMethod("AddSprite", All | BindingFlags.DeclaredOnly), typeof(Atlases), nameof(KeepLoaded));
            foreach (var type in typeof(UIComponent).Assembly.GetTypes().Where(t => typeof(UIComponent).IsAssignableFrom(t)))
            {
                var atlas = type.GetProperty("atlas", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (atlas != null && atlas.GetGetMethod() != null && atlas.PropertyType == typeof(UITextureAtlas))
                    Patcher.After(atlas.GetGetMethod(), typeof(Atlases), nameof(UseDefault));
            }
        }

        /// <summary>In the game every control draws from one atlas, the default one, and mods add their own sprites to it.
        /// Here the controls that were made
        /// from the game's XML carry their own copy, without those sprites. Controls that carry such a copy draw from the default one.</summary>
        static void UseDefault(ref UITextureAtlas __result)
        {
            if (__result == null || __result.name != "Ingame") return;
            var view = UIView.GetAView();
            if (view == null || view.defaultAtlas == null || ReferenceEquals(view.defaultAtlas, __result)) return;
            if (view.defaultAtlas.count >= __result.count) __result = view.defaultAtlas;
        }

        /// <summary>An atlas that a mod makes while it runs is kept by nothing that Unity counts, so the clean-up of unused assets would remove it,
        /// and the buttons that use it would be blank.</summary>
        static void KeepLoaded(UITextureAtlas __instance)
        {
            try
            {
                __instance.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                var material = __instance.material;
                if (material == null) return;
                material.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                if (material.mainTexture != null) material.mainTexture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            }
            catch (Exception e)
            {
                Log("an atlas of the mod may lose its pictures: " + e.Message);
            }
        }
    }
}
