namespace CSLPanelViewer;

/// <summary>The list of panels: those of the mod, and the game's in three groups. Below a panel are its variants.</summary>
sealed class PanelTree : TreeView
{
    static readonly string[] otherInfoPanels = ["FootballPanel", "FestivalPanel", "ChirpXPanel", "VarsitySportsArenaPanel"];

    string find = "";
    bool filling;

    /// <summary>Someone picked a panel. Not raised for what this program selects itself.</summary>
    public event Action<Panel> PanelPicked;

    public PanelTree()
    {
        Dock = DockStyle.Fill;
        HideSelection = false;
        ShowLines = false;
        FullRowSelect = true;
        BorderStyle = BorderStyle.FixedSingle;
    }

    protected override void OnAfterSelect(TreeViewEventArgs e)
    {
        base.OnAfterSelect(e);
        if (!filling && e.Node.Tag is Panel panel) PanelPicked?.Invoke(panel);
    }

    /// <summary>Makes the list again, with only the panels that have this text. What was open and selected stays so.</summary>
    public void Fill(Mod mod, string text, Panel selected)
    {
        find = text.Trim();
        var opened = Entries().Concat(Groups()).Where(n => n.IsExpanded).Select(TitleOf).ToHashSet();
        filling = true;
        BeginUpdate();
        Nodes.Clear();
        if (mod != null) AddGroup(mod.title, mod.AllPanels(), true, opened);
        if (File.Exists(App.PanelList))
        {
            var game = Panel.AllOfGame();
            AddGroup("Game: buildings, people, vehicles, areas", game.Where(IsInfoPanel), mod == null, opened);
            AddGroup("Game: info views", game.Where(IsInfoView), false, opened);
            AddGroup("Game: other windows", game.Where(p => !IsInfoPanel(p) && !IsInfoView(p)), false, opened);
        }
        var entry = selected == null ? null : EntryOf(selected.title);
        if (entry != null) SelectedNode = entry;
        EndUpdate();
        filling = false;
    }

    /// <summary>The panel with this title, or null.</summary>
    public Panel Find(string title) => EntryOf(title)?.Tag as Panel;

    /// <summary>Selects the panel with this title, or else the first one, and returns it.</summary>
    public Panel SelectOrFirst(string title)
    {
        var entry = EntryOf(title) ?? Entries().FirstOrDefault();
        if (entry == null) return null;
        filling = true;
        SelectedNode = entry;
        filling = false;
        entry.EnsureVisible();
        return (Panel)entry.Tag;
    }

    static bool IsInfoPanel(Panel panel) => panel.title.EndsWith("WorldInfoPanel") || otherInfoPanels.Contains(panel.title);

    static bool IsInfoView(Panel panel) => panel.title.EndsWith("InfoViewPanel");

    IEnumerable<TreeNode> Groups() => Nodes.Cast<TreeNode>();

    IEnumerable<TreeNode> Entries() => Groups().SelectMany(g => g.Nodes.Cast<TreeNode>()).SelectMany(e => e.Nodes.Cast<TreeNode>().Prepend(e));

    TreeNode EntryOf(string title) => Entries().FirstOrDefault(e => ((Panel)e.Tag).title == title);

    /// <summary>Without the number of panels behind the title of a group.</summary>
    static string TitleOf(TreeNode node) => node.Tag is Panel panel ? panel.title : node.Text[..Math.Max(0, node.Text.LastIndexOf(" ("))];

    bool Matches(string text) => text.Contains(find, StringComparison.OrdinalIgnoreCase);

    void AddGroup(string title, IEnumerable<Panel> panels, bool open, HashSet<string> opened)
    {
        var group = new TreeNode(title);
        foreach (var panel in panels.Where(p => Matches(p.title) || p.Variants.Any(v => Matches(v.Variant))))
        {
            var entry = new TreeNode(panel.title) { Tag = panel };
            foreach (var variant in panel.Variants.Where(v => Matches(panel.title) || Matches(v.Variant)))
                entry.Nodes.Add(new TreeNode(variant.Variant) { Tag = variant });
            group.Nodes.Add(entry);
            if (opened.Contains(panel.title) || !Matches(panel.title)) entry.Expand();
        }
        if (group.Nodes.Count == 0) return;
        group.Text += " (" + group.Nodes.Count + ")";
        Nodes.Add(group);
        if (open || find.Length > 0 || opened.Contains(title)) group.Expand();
    }
}
