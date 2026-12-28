#if CSL_PRESENT
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using ColossalFramework.UI;
using ICities;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Unattended mode: renders the UI to a PNG and quits. Driven by command line arguments:
    ///   -cslOut file.png      turns this mode on; where to write the screenshot
    ///   -cslXml ui.xml        exported UI to load
    ///   -cslRole name         which hierarchy of the XML to show (default FactoryPanel)
    ///   -cslScenario s.dll    runs a scenario after the mod is loaded, see <see cref="HarnessScenario"/>; its panel is the one to crop to
    ///   -cslScenarioArgs "…"  text handed to the scenario
    ///   -cslMod, -cslAlsoMod, -cslRun    the mods, see <see cref="ModSession"/>
    ///   -cslLevel             also simulate OnLevelLoaded on the mod
    ///   -cslSettings          also open the mod's options page
    ///   -cslWidth / -cslHeight   screen size (default 1920 x 1080)
    ///   -cslStubs             keep the placeholder game panels visible
    ///   -cslFull              do not write the cropped close-up of the loaded panel
    /// Also writes file.txt: every component with its position, size, sprite and text.
    /// </summary>
    public sealed class HarnessBatch : MonoBehaviour
    {
        private const float CropMargin = 20f;

        private static readonly string[] dumpedProperties = { "backgroundSprite", "spriteName", "normalBgSprite", "normalFgSprite", "text" };

        private static RenderTexture target;

        private UIEnvironment env;
        private ModHost host;

        public static bool Active { get { return !string.IsNullOrEmpty(CommandLine.Text("-cslOut")); } }

        public static string OutputPath { get { return Path.GetFullPath(CommandLine.Text("-cslOut")); } }

        /// <summary>The off-screen image the UI is drawn into, or null when running normally.</summary>
        public static RenderTexture Target
        {
            get
            {
                if (!Active) return null;
                if (target == null)
                {
                    int width = CommandLine.Number("-cslWidth", 1920);
                    int height = CommandLine.Number("-cslHeight", 1080);
                    target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                    target.Create();
                }
                return target;
            }
        }

        public static void Begin(GameObject owner, UIEnvironment env, ModHost host)
        {
            HarnessBatch batch = owner.AddComponent<HarnessBatch>();
            batch.env = env;
            batch.host = host;
            batch.StartCoroutine(batch.Run());
        }

        /// <summary>Writes a picture without quitting. Used to test the live view unattended.</summary>
        public static void Capture(UIEnvironment env, UIComponent panel)
        {
            WriteImage(env, OutputPath, panel);
        }

        private IEnumerator Run()
        {
            UIComponent panel = null;
            bool hasScenario = CommandLine.Text("-cslScenario") != null;
            int exitCode = 0;

            env.SetStubsVisible(CommandLine.Has("-cslStubs"));
            yield return null;

            try
            {
                if (CommandLine.Text("-cslMod") != null && !LoadMod()) exitCode = 2;
                string xml = CommandLine.Text("-cslXml");
                if (xml != null && !hasScenario) panel = UIXmlLoader.Load(env, xml);
            }
            catch (Exception e)
            {
                HarnessLog.Add("Batch load failed: " + e);
                exitCode = 2;
            }

            if (hasScenario)
            {
                yield return StartCoroutine(HarnessScenario.RunFromCommandLine(env));
                panel = HarnessScenario.Panel;
                if (HarnessScenario.Error != null) exitCode = 4;
            }

            // Let the layout settle and the UIView rebuild its mesh.
            for (int i = 0; i < 10; i++) yield return null;

            try
            {
                env.LogRenderState();
                WriteImage(env, OutputPath, panel);
                File.WriteAllText(Path.ChangeExtension(OutputPath, ".txt"), DescribeComponents());
                HarnessLog.Add("Batch screenshot written to " + OutputPath);
            }
            catch (Exception e)
            {
                HarnessLog.Add("Batch capture failed: " + e);
                exitCode = 3;
            }
            Quit(exitCode);
        }

        /// <summary>Only the editor can pass the code on: Application.Quit has no such argument in Unity 5.6.</summary>
        private static void Quit(int exitCode)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(exitCode);
#else
            Application.Quit();
#endif
        }

        private bool LoadMod()
        {
            ModSession mods = new ModSession(env, host, HarnessLog.Add);
            bool loaded = mods.Load();
            mods.RunWithScenario(null);
            if (CommandLine.Has("-cslLevel")) host.SimulateLevelLoaded(LoadMode.NewGame);
            if (CommandLine.Has("-cslSettings")) host.ShowSettings();
            return loaded;
        }

        private static void WriteImage(UIEnvironment env, string output, UIComponent panel)
        {
            env.UICamera.clearFlags = CameraClearFlags.SolidColor;
            env.UICamera.backgroundColor = env.Backdrop;
            env.UICamera.Render();

            RenderTexture.active = Target;
            Texture2D picture = new Texture2D(Target.width, Target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;

            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllBytes(output, picture.EncodeToPNG());
            if (panel == null || CommandLine.Has("-cslFull")) return;

            Texture2D closeUp = Crop(picture, panel, picture.height / env.ScreenResolution.y);
            File.WriteAllBytes(Path.ChangeExtension(output, ".panel.png"), closeUp.EncodeToPNG());
        }

        /// <summary>The part of the picture with the panel. The rows of a texture count from the bottom, those of the UI from the top.</summary>
        private static Texture2D Crop(Texture2D picture, UIComponent panel, float scale)
        {
            Vector3 position = panel.absolutePosition;
            int left = Mathf.Clamp((int)((position.x - CropMargin) * scale), 0, picture.width - 1);
            int right = Mathf.Clamp((int)((position.x + panel.width + CropMargin) * scale), left + 1, picture.width);
            int top = Mathf.Clamp((int)((position.y - CropMargin) * scale), 0, picture.height - 1);
            int bottom = Mathf.Clamp((int)((position.y + panel.height + CropMargin) * scale), top + 1, picture.height);

            Texture2D part = new Texture2D(right - left, bottom - top, TextureFormat.RGB24, false);
            part.SetPixels(picture.GetPixels(left, picture.height - bottom, part.width, part.height));
            part.Apply();
            return part;
        }

        private string DescribeComponents()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("UI resolution " + env.ScreenResolution);
            foreach (Transform child in env.View.transform) Describe(text, child, 0);
            return text.ToString();
        }

        private static void Describe(StringBuilder text, Transform transform, int depth)
        {
            text.Append(' ', depth * 2).Append(transform.name);
            UIComponent component = transform.GetComponent<UIComponent>();
            if (component != null) Describe(text, component);
            if (!transform.gameObject.activeSelf) text.Append(" INACTIVE");
            text.AppendLine();
            foreach (Transform child in transform) Describe(text, child, depth + 1);
        }

        private static void Describe(StringBuilder text, UIComponent component)
        {
            text.Append(" [" + component.GetType().Name + "]");
            text.Append(" pos=" + component.relativePosition.x.ToString("0.#") + "," + component.relativePosition.y.ToString("0.#"));
            text.Append(" size=" + component.width.ToString("0.#") + "x" + component.height.ToString("0.#"));
            text.Append(" z=" + component.zOrder);
            if (!component.isVisible) text.Append(" HIDDEN");
            foreach (string name in dumpedProperties)
            {
                PropertyInfo property = component.GetType().GetProperty(name);
                if (property == null || property.PropertyType != typeof(string)) continue;
                string value = (string)property.GetValue(component, null);
                if (!string.IsNullOrEmpty(value)) text.Append(" " + name + "=\"" + value.Replace("\n", "\\n") + "\"");
            }
        }
    }
}
#endif
