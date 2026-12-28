using System.Text.RegularExpressions;

namespace CSLPanelViewer;

/// <summary>Finds the panels of a mod in its source, without building it.</summary>
static class PanelClasses
{
    const string NamespaceLine = @"^\s*namespace\s+([\w.]+)";
    const string ClassLine = @"^[ \t]*((?:(?:public|internal|sealed|abstract|partial)\s+)*)class\s+(\w+)\s*:\s*([\w.]+)";

    record FoundClass(string FullName, string Parent, bool IsAbstract);

    /// <summary>Full names of the classes that derive from UIPanel, directly or through another class of the mod.</summary>
    public static List<string> In(string folder)
    {
        var classes = new Dictionary<string, FoundClass>();
        foreach (var file in SourceFiles.In(folder).Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            string text;
            try
            {
                text = File.ReadAllText(file);
            }
            catch (IOException)
            {
                continue;      // the editor is saving it: the source is read again after that
            }
            AddClasses(text, classes);
        }
        return classes.Where(c => !c.Value.IsAbstract && IsPanel(c.Key, classes)).Select(c => c.Value.FullName).Order(StringComparer.Ordinal).ToList();
    }

    static void AddClasses(string source, Dictionary<string, FoundClass> classes)
    {
        var space = Regex.Match(source, NamespaceLine, RegexOptions.Multiline);
        foreach (Match line in Regex.Matches(source, ClassLine, RegexOptions.Multiline))
        {
            var name = line.Groups[2].Value;
            var parent = line.Groups[3].Value;
            var fullName = space.Success ? space.Groups[1].Value + "." + name : name;
            classes.TryAdd(name, new FoundClass(fullName, parent[(parent.LastIndexOf('.') + 1)..], line.Groups[1].Value.Contains("abstract")));
        }
    }

    static bool IsPanel(string name, Dictionary<string, FoundClass> classes)
    {
        // two classes with the same name could go round
        for (int i = 0; i < 10 && classes.TryGetValue(name, out var found); i++)
            name = found.Parent;
        return name is "UIPanel" or "UIScrollablePanel";
    }
}
