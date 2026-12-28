#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>Makes the folder in Scenarios for another mod, with the panel classes that its source has.</summary>
    public static class HarnessNewMod
    {
        /// <summary>Returns what is wrong, or null when the folder was made.</summary>
        public static string Create(string project, out string folder)
        {
            folder = Path.GetFileNameWithoutExtension(project);
            string target = Path.Combine(HarnessLive.Root, folder);
            if (Directory.Exists(target)) return "There already is a folder for " + folder + " in Scenarios.";

            List<LivePanel> panels = new List<LivePanel>();
            foreach (string name in FindPanels(Path.GetDirectoryName(project)))
            {
                panels.Add(new LivePanel { title = name.Substring(name.LastIndexOf('.') + 1), fixedArgs = "class=" + name });
            }
            if (panels.Count == 0)
                return "No class in this mod is a UIPanel, so there is nothing to open yet. "
                    + "Panels made in another way need their own code, see the Example folder.";

            string text = File.ReadAllText(project);
            Match assembly = Regex.Match(text, "<AssemblyName>([^<$]+)</AssemblyName>");
            LiveMod mod = new LiveMod
            {
                title = folder,
                modProject = project.Replace('\\', '/'),
                modDll = (assembly.Success ? assembly.Groups[1].Value.Trim() : folder) + ".dll",
                panels = panels.ToArray()
            };

            Directory.CreateDirectory(target);
            string template = Path.Combine(HarnessLive.Root, "Template");
            File.Copy(Path.Combine(template, "Scenario.cs"), Path.Combine(target, "Scenario.cs"));
            File.Copy(Path.Combine(template, "Scenario.csproj"), Path.Combine(target, folder + "Scenario.csproj"));
            File.WriteAllText(Path.Combine(target, "panels.json"), JsonUtility.ToJson(mod, true));
            return null;
        }

        /// <summary>Full names of the classes that derive from UIPanel, directly or through another class of the mod.</summary>
        public static List<string> FindPanels(string root)
        {
            Dictionary<string, string> parents = new Dictionary<string, string>(), full = new Dictionary<string, string>();
            List<string> isAbstract = new List<string>();
            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains("\\obj\\") || file.Contains("\\bin\\")) continue;
                string text = File.ReadAllText(file);
                Match space = Regex.Match(text, @"^\s*namespace\s+([\w.]+)", RegexOptions.Multiline);
                foreach (Match m in Regex.Matches(text,
                    @"^[ \t]*((?:(?:public|internal|sealed|abstract|partial)\s+)*)class\s+(\w+)\s*:\s*([\w.]+)", RegexOptions.Multiline))
                {
                    string name = m.Groups[2].Value;
                    if (parents.ContainsKey(name)) continue;
                    parents[name] = m.Groups[3].Value.Substring(m.Groups[3].Value.LastIndexOf('.') + 1);
                    full[name] = space.Success ? space.Groups[1].Value + "." + name : name;
                    if (m.Groups[1].Value.Contains("abstract")) isAbstract.Add(name);
                }
            }

            List<string> found = new List<string>();
            foreach (string name in parents.Keys)
            {
                string up = name;
                for (int i = 0; i < 10 && parents.ContainsKey(up); i++) up = parents[up];
                if ((up == "UIPanel" || up == "UIScrollablePanel") && !isAbstract.Contains(name)) found.Add(full[name]);
            }
            found.Sort(StringComparer.Ordinal);
            return found;
        }
    }
}
#endif
