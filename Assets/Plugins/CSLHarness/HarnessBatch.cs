#if CSL_PRESENT
using System;
using System.Collections;
using System.Globalization;
using System.IO;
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
    ///   -cslScenario s.dll    runs CSLScenario.Scenario.Run(UIView, Func&lt;string, UIComponent&gt; loadRole, string args)
    ///                         after the mod is loaded; the last UIComponent it yields is the panel to crop to
    ///   -cslScenarioArgs "…"  text handed to the scenario
    ///   -cslMod mod.dll       mod to load
    ///   -cslLevel             also simulate OnLevelLoaded on the mod
    ///   -cslSettings          also open the mod's options page
    ///   -cslWidth / -cslHeight   screen size (default 1920 x 1080)
    ///   -cslStubs             keep the placeholder game panels visible
    ///   -cslFull              do not write the cropped close-up of the loaded XML panel
    /// Also writes file.txt: every component with its position, size, sprite and text.
    /// </summary>
    public sealed class HarnessBatch : MonoBehaviour
    {
        private static RenderTexture target;

        public static bool Active { get { return !string.IsNullOrEmpty(Arg("-cslOut")); } }

        public static bool Has(string name)
        {
            return Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;
        }

        public static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static int IntArg(string name, int fallback)
        {
            int v;
            return int.TryParse(Arg(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v > 0 ? v : fallback;
        }

        /// <summary>The off-screen image the UI is drawn into, or null when running normally.</summary>
        public static RenderTexture Target
        {
            get
            {
                if (!Active) return null;
                if (target == null)
                {
                    target = new RenderTexture(IntArg("-cslWidth", 1920), IntArg("-cslHeight", 1080), 24, RenderTextureFormat.ARGB32);
                    target.Create();
                }
                return target;
            }
        }

        private UIEnvironment env;
        private ModHost host;
        private readonly ExtraMods others = new ExtraMods();

        public static void Begin(GameObject go, UIEnvironment env, ModHost host)
        {
            HarnessBatch b = go.AddComponent<HarnessBatch>();
            b.env = env;
            b.host = host;
            b.StartCoroutine(b.Run());
        }

        private IEnumerator Run()
        {
            string output = Path.GetFullPath(Arg("-cslOut"));
            UIComponent root = null;
            int exit = 0;

            env.SetStubsVisible(Has("-cslStubs"));
            yield return null;

            try
            {
                string mod = Arg("-cslMod");
                if (mod != null)
                {
                    if (!host.Load(mod)) exit = 2;
                    string more = others.Load(env, Arg("-cslAlsoMod")); if (more != null) HarnessLog.Add(more);
                    if (Has("-cslRun")) HarnessScenario.CityReady = delegate { string error = host.Enable(); if (error != null) HarnessLog.Add(error); host.MakeSettings(); error = others.Enable(); if (error != null) HarnessLog.Add(error); others.MakeSettings(); };
                    if (Has("-cslRun")) HarnessScenario.LevelReady = delegate { host.SimulateLevelLoaded(LoadMode.LoadGame); others.SimulateLevelLoaded(LoadMode.LoadGame); };
                    if (Has("-cslLevel")) host.SimulateLevelLoaded(LoadMode.NewGame);
                    if (Has("-cslSettings")) host.ShowSettings();
                }

                string xml = Arg("-cslXml");
                if (xml != null && Arg("-cslScenario") == null) root = UIXmlLoader.Load(env, xml);
            }
            catch (Exception e)
            {
                HarnessLog.Add("Batch load failed: " + e);
                exit = 2;
            }

            if (Arg("-cslScenario") != null)
            {
                yield return StartCoroutine(HarnessScenario.Run(env, Arg("-cslScenario"), Arg("-cslXml"), Arg("-cslScenarioArgs")));
                root = HarnessScenario.Panel;
                if (HarnessScenario.Error != null) exit = 4;
            }

            // Let the layout settle and the UIView rebuild its mesh.
            for (int i = 0; i < 10; i++) yield return null;

            try
            {
                env.LogRenderState();
                WriteImage(output, root);
                File.WriteAllText(Path.ChangeExtension(output, ".txt"), Dump());
                HarnessLog.Add("Batch screenshot written to " + output);
            }
            catch (Exception e)
            {
                HarnessLog.Add("Batch capture failed: " + e);
                exit = 3;
            }

            #if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(exit);
            #else
                Application.Quit();
            #endif
        }

        /// <summary>Writes a picture without quitting. Used to test the live view unattended.</summary>
        public static void Capture(UIEnvironment env, string output, UIComponent root)
        {
            HarnessBatch b = env.gameObject.AddComponent<HarnessBatch>();
            b.env = env;
            b.WriteImage(output, root);
            Destroy(b);
        }

        private void WriteImage(string output, UIComponent root)
        {
            RenderTexture rt = Target;
            env.UICamera.clearFlags = CameraClearFlags.SolidColor;
            env.UICamera.backgroundColor = env.Backdrop;
            env.UICamera.Render();

            RenderTexture.active = rt;
            Texture2D shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            shot.Apply();
            RenderTexture.active = null;

            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllBytes(output, shot.EncodeToPNG());

            if (root == null || Has("-cslFull")) return;

            float k = rt.height / env.ScreenResolution.y;
            Vector3 pos = root.absolutePosition;
            int x0 = Mathf.Clamp((int)((pos.x - 20f) * k), 0, rt.width - 1);
            int x1 = Mathf.Clamp((int)((pos.x + root.width + 20f) * k), x0 + 1, rt.width);
            int y0 = Mathf.Clamp((int)((pos.y - 20f) * k), 0, rt.height - 1);
            int y1 = Mathf.Clamp((int)((pos.y + root.height + 20f) * k), y0 + 1, rt.height);

            Texture2D crop = new Texture2D(x1 - x0, y1 - y0, TextureFormat.RGB24, false);
            crop.SetPixels(shot.GetPixels(x0, rt.height - y1, x1 - x0, y1 - y0));
            crop.Apply();
            File.WriteAllBytes(Path.ChangeExtension(output, ".panel.png"), crop.EncodeToPNG());
        }

        private string Dump()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("UI resolution " + env.ScreenResolution);
            foreach (Transform child in env.View.transform) Dump(sb, child, 0);
            return sb.ToString();
        }

        private static void Dump(StringBuilder sb, Transform t, int depth)
        {
            UIComponent c = t.GetComponent<UIComponent>();
            sb.Append(' ', depth * 2).Append(t.name);
            if (c != null)
            {
                sb.Append(" [" + c.GetType().Name + "] pos=" + c.relativePosition.x.ToString("0.#") + "," + c.relativePosition.y.ToString("0.#") +
                          " size=" + c.width.ToString("0.#") + "x" + c.height.ToString("0.#") + " z=" + c.zOrder);
                if (!c.isVisible) sb.Append(" HIDDEN");
                foreach (string p in new string[] { "backgroundSprite", "spriteName", "normalBgSprite", "normalFgSprite", "text" })
                {
                    System.Reflection.PropertyInfo info = c.GetType().GetProperty(p);
                    string v = info != null && info.PropertyType == typeof(string) ? info.GetValue(c, null) as string : null;
                    if (!string.IsNullOrEmpty(v)) sb.Append(" " + p + "=\"" + v.Replace("\n", "\\n") + "\"");
                }
            }
            if (!t.gameObject.activeSelf) sb.Append(" INACTIVE");
            sb.AppendLine();
            foreach (Transform child in t) Dump(sb, child, depth + 1);
        }
    }
}
#endif
