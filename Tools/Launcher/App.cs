using System.Text.Encodings.Web;
using System.Text.Json;

namespace CSLPanelViewer;

/// <summary>Where everything is, and the start of the program.</summary>
public static class App
{
    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static readonly string Root = FindRoot();
    public static string Scenarios => Path.Combine(Root, "Scenarios");
    public static string Live => Path.Combine(Scenarios, "live");
    public static string Viewer => Path.Combine(Root, "Viewer", "Viewer.exe");
    public static string ViewerData => Path.Combine(Root, "Viewer", "Viewer_Data");
    public static string ViewerManaged => Path.Combine(ViewerData, "Managed");
    public static string GameUI => Path.Combine(Root, "GameUI");
    public static string UiXml => Path.Combine(GameUI, "ui.xml");
    public static string PanelList => Path.Combine(GameUI, "panels", "list.txt");
    public static string GameScenario => Path.Combine(Live, "Game", "scenario", "GameScenario.dll");

    /// <summary>The projects in Scenarios find the game through this file.</summary>
    public static string GameProps => Path.Combine(Live, "local.props");

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (!File.Exists(Viewer) || !Directory.Exists(Scenarios))
        {
            MessageBox.Show("The folders Viewer and Scenarios have to be next to this program. Unpack the whole zip first.", "CSL Panel Viewer");
            return;
        }
        Application.Run(new MainForm(args));
    }

    static string FindRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            if (Directory.Exists(Path.Combine(folder.FullName, "Scenarios", "Shared"))) return folder.FullName;
        return AppContext.BaseDirectory;
    }
}
