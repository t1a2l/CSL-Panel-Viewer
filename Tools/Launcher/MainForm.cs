using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CSLPanelViewer;

public class MainForm : Form
{
    readonly Settings settings = Settings.Load();
    readonly ComboBox mods = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    readonly TextBox search = new() { PlaceholderText = "Search panels", Dock = DockStyle.Fill };
    readonly TreeView tree = new() { Dock = DockStyle.Fill, HideSelection = false, ShowLines = false, FullRowSelect = true, BorderStyle = BorderStyle.FixedSingle };
    readonly TableLayoutPanel fields = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
    readonly CheckBox runMod = new() { Text = "Show the mod's changes on game panels", AutoSize = true };
    readonly Button more = new() { Text = "Load more mods...", AutoSize = true, Margin = new Padding(0, 3, 4, 3) };
    readonly HashSet<string> alsoBuilt = [];
    readonly System.Windows.Forms.Panel host = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(33, 38, 48) };
    readonly Label status = new() { Dock = DockStyle.Bottom, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 0, 0) };
    readonly TextBox errors = new() { Dock = DockStyle.Bottom, Height = 150, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Visible = false, BackColor = Color.FromArgb(255, 240, 238), Font = new Font("Consolas", 9f) };
    readonly Button problems = new() { Dock = DockStyle.Right, AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Color.Firebrick, Visible = false };
    readonly Label loading = new() { AutoSize = false, Size = new Size(360, 70), TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.FromArgb(52, 60, 76), ForeColor = Color.White, Font = new Font("Segoe UI", 12f), Visible = false };
    readonly ToolTip tips = new();
    readonly System.Windows.Forms.Timer fieldTimer = new() { Interval = 600 }, saveTimer = new() { Interval = 350 };
    readonly List<FileSystemWatcher> watchers = [];
    readonly string[] args;

    Process viewer; System.Windows.Forms.Panel view; string statusFile; DateTime statusRead;
    bool modDirty = true, scenarioBuilt, gameDirty = true, setUp, busy, again, filling;
    Panel current;

    public MainForm(string[] args)
    {
        this.args = args;
        Text = "CSL Panel Viewer"; Width = 1500; Height = 900; StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 9.5f); MinimumSize = new Size(800, 500);

        var add = Button("Add a mod...", AddMod, "Select the project file (.csproj) of your mod");
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(6) };
        var top = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.Controls.Add(mods); top.Controls.Add(add);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty };
        buttons.Controls.Add(Button("Reopen", () => Open(), "Opens the panel again with fresh data"));
        buttons.Controls.Add(Button("Save picture...", SavePicture, "Writes the panel to a PNG file"));
        buttons.Controls.Add(Button("Files", OpenFiles, "The files that decide what the panels show: panels.json and Scenario.cs for a mod, Samples.cs for the game"));
        buttons.Controls.Add(Button("Setup", () => RunSetup(true), "Reads the game again, for example after a game update"));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (Control c in new Control[] { top, search, tree, fields, runMod, more, buttons }) { left.RowStyles.Add(new RowStyle(c == tree ? SizeType.Percent : SizeType.AutoSize, 100)); left.Controls.Add(c); }

        var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, Size = ClientSize, SplitterDistance = 340 };
        split.Panel1.Controls.Add(left);
        split.Panel2.Controls.Add(host); split.Panel2.Controls.Add(errors); split.Panel2.Controls.Add(status);
        status.Controls.Add(problems); host.Controls.Add(loading);
        problems.FlatAppearance.BorderSize = 0;
        problems.Click += (_, _) => { errors.Visible = !errors.Visible; ProblemText(); };
        Controls.Add(split);

        runMod.Checked = settings.showMod;
        runMod.CheckedChanged += (_, _) => { settings.showMod = runMod.Checked; settings.Save(); if (current?.OfGame == true) Open(); };
        mods.SelectedIndexChanged += (_, _) => { if (!filling) PickMod(); };
        more.Click += (_, _) => PickMore();
        tips.SetToolTip(more, "Mods that are loaded together with the chosen one, as in the game: each changes the game's panels with its own patches");
        search.TextChanged += (_, _) => FillTree();
        tree.AfterSelect += (_, e) => { if (!filling && e.Node.Tag is Panel p) PickPanel(p); };
        Activated += (_, _) => FitView();
        host.Resize += (_, _) => { FitView(); if (loading.Visible) loading.Location = new Point((host.Width - loading.Width) / 2, (host.Height - loading.Height) / 2); };
        fieldTimer.Tick += (_, _) => { fieldTimer.Stop(); settings.Save(); Open(); };
        saveTimer.Tick += (_, _) => { saveTimer.Stop(); RefreshPanels(); Open(); };
        var poll = new System.Windows.Forms.Timer { Interval = 500 }; poll.Tick += (_, _) => Poll(); poll.Start();
        Shown += (_, _) => Begin();
        FormClosed += (_, _) => { Stop(viewer); DropSpare(); };
    }

    Mod Current => mods.SelectedItem as Mod;

    List<Mod> Also() => Current == null ? [] : mods.Items.OfType<Mod>().Where(m => settings.also.Contains(m.Folder) && m.Folder != Current.Folder).ToList();

    void PickMore()
    {
        using var form = new Form { Text = "Load more mods", Width = 420, Height = 380, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, Font = Font };
        var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
        foreach (var m in mods.Items.OfType<Mod>().Where(m => m.Folder != Current.Folder)) list.Items.Add(m, settings.also.Contains(m.Folder));
        var note = new Label { Text = "These are loaded together with " + Current.title + ".", Dock = DockStyle.Top, Height = 28, Padding = new Padding(6, 6, 0, 0) };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 90 }; var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90 };
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
        bottom.Controls.Add(cancel); bottom.Controls.Add(ok);
        form.Controls.Add(list); form.Controls.Add(note); form.Controls.Add(bottom); form.AcceptButton = ok; form.CancelButton = cancel;
        if (form.ShowDialog(this) != DialogResult.OK) return;
        settings.also = list.CheckedItems.OfType<Mod>().Select(m => m.Folder).ToArray(); settings.Save();
        MoreText(); modDirty = true;
        Open();
    }

    void MoreText() => more.Text = Also().Count == 0 ? "Load more mods..." : "More mods (" + Also().Count + ")...";

    Button Button(string text, Action click, string tip)
    {
        var b = new Button { Text = text, AutoSize = true, Margin = new Padding(0, 3, 4, 3) };
        b.Click += (_, _) => click(); tips.SetToolTip(b, tip);
        return b;
    }

    void Say(string text) { status.Text = text; if (loading.Visible) loading.Text = text; }

    void Loading(bool on)
    {
        loading.Visible = on;
        if (!on) return;
        loading.Text = "Loading panel...";
        loading.Location = new Point((host.Width - loading.Width) / 2, (host.Height - loading.Height) / 2);
        loading.BringToFront();
    }

    void ProblemText() { problems.Text = errors.Visible ? "Hide errors" : "Show errors"; }

    /// <summary>A failed build opens the box with errors. Errors of a panel that did open only show a button, so that they do not take its place.</summary>
    void ShowErrors(string text, bool open = true)
    {
        bool wasNew = errors.Text.Length == 0;
        text = (text ?? "").Trim().Replace("\r\n", "\n").Replace("\n", "\r\n");
        if (errors.Text != text) errors.Text = text;
        problems.Visible = text.Length > 0;
        errors.Visible = text.Length > 0 && (open || errors.Visible && !wasNew);
        ProblemText();
    }

    // ------------------------------------------------------------------ lists

    string Option(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }

    void Begin()
    {
        settings.mod = Option("--mod") ?? settings.mod; settings.panel = Option("--panel") ?? settings.panel;
        FillMods();
        RunSetup(false);
    }

    async void RunSetup(bool again)
    {
        if (busy) return;
        if (!App.IsGame(settings.managed)) settings.managed = App.FindGame() ?? "";
        if (!App.IsGame(settings.managed))
        {
            using var pick = new FolderBrowserDialog { Description = "Cities: Skylines was not found. Select the folder of the game (Cities_Skylines).", UseDescriptionForTitle = true };
            if (pick.ShowDialog(this) == DialogResult.OK)
                settings.managed = new[] { "", "Managed", @"Cities_Data\Managed" }.Select(p => Path.Combine(pick.SelectedPath, p)).FirstOrDefault(App.IsGame) ?? "";
            if (!App.IsGame(settings.managed)) { Say("Press Setup and select the folder of Cities: Skylines."); return; }
        }
        if (again || settings.gameStamp != App.GameStamp(settings.managed) || !File.Exists(App.PanelList) || !File.Exists(App.GameScenario) || !File.Exists(Path.Combine(App.ViewerManaged, "ColossalManaged.dll")))
        {
            busy = true; UseWaitCursor = true;
            Stop(viewer); viewer = null;
            string error;
            try { error = await App.Setup(settings, Say); } catch (Exception e) { error = e.Message; }
            busy = false; UseWaitCursor = false;
            ShowErrors(error);
            if (error != null) { Say("Setup did not finish. Solve the problem below and press Setup again."); return; }
            gameDirty = false;
        }
        else
        {
            busy = true;
            try { await App.ReadRoad(settings, Say); } catch { }      // the junction is grey then
            busy = false;
        }
        setUp = true;
        PickMod();
    }

    void FillMods()
    {
        filling = true;
        mods.Items.Clear(); mods.Items.Add("No mod, only the game's panels");
        var all = Mod.All(out var problem);
        foreach (var m in all) mods.Items.Add(m);
        if (problem != null) ShowErrors(problem);
        mods.SelectedItem = mods.Items.OfType<Mod>().FirstOrDefault(m => m.Folder == settings.mod) ?? mods.Items[0];
        filling = false;
    }

    void PickMod()
    {
        settings.mod = Current?.Folder ?? "";
        settings.also = settings.also.Where(f => f != settings.mod).ToArray();
        modDirty = true; scenarioBuilt = false;
        runMod.Visible = Current != null;
        more.Visible = Current != null; MoreText();
        FillTree();
        Watch();
        var first = Nodes().FirstOrDefault(n => ((Panel)n.Tag).title == settings.panel) ?? Nodes().FirstOrDefault();
        if (first == null) return;
        filling = true; tree.SelectedNode = first; filling = false;
        first.EnsureVisible();
        PickPanel((Panel)first.Tag);
    }

    IEnumerable<TreeNode> Nodes() => tree.Nodes.Cast<TreeNode>().SelectMany(g => g.Nodes.Cast<TreeNode>()).SelectMany(n => n.Nodes.Cast<TreeNode>().Prepend(n));

    void FillTree()
    {
        filling = true;
        var opened = Nodes().Concat(tree.Nodes.Cast<TreeNode>()).Where(n => n.IsExpanded).Select(Plain).ToHashSet();
        static string Plain(TreeNode n) => n.Tag is Panel p ? p.title : n.Text[..Math.Max(0, n.Text.LastIndexOf(" ("))];
        var find = search.Text.Trim(); bool Has(string s) => s.Contains(find, StringComparison.OrdinalIgnoreCase);
        tree.BeginUpdate(); tree.Nodes.Clear();
        void Group(string title, IEnumerable<Panel> panels, bool open)
        {
            var node = new TreeNode(title);
            foreach (var p in panels.Where(p => Has(p.title) || p.Variants.Any(v => Has(v.Variant))))
            {
                var entry = new TreeNode(p.title) { Tag = p };
                foreach (var v in p.Variants.Where(v => Has(p.title) || Has(v.Variant))) entry.Nodes.Add(new TreeNode(v.Variant) { Tag = v });
                node.Nodes.Add(entry);
                if (opened.Contains(p.title) || find.Length > 0 && !Has(p.title)) entry.Expand();
            }
            node.Text += " (" + node.Nodes.Count + ")";
            if (node.Nodes.Count == 0) return;
            tree.Nodes.Add(node);
            if (open || find.Length > 0 || opened.Contains(title)) node.Expand();
        }
        if (Current != null) Group(Current.title, Current.AllPanels(), true);
        if (File.Exists(App.PanelList))
        {
            var game = GamePanels.All();
            bool World(Panel p) => p.title.EndsWith("WorldInfoPanel") || p.title is "FootballPanel" or "FestivalPanel" or "ChirpXPanel" or "VarsitySportsArenaPanel";
            bool View(Panel p) => p.title.EndsWith("InfoViewPanel");
            Group("Game: buildings, people, vehicles, areas", game.Where(World), Current == null);
            Group("Game: info views", game.Where(View), false);
            Group("Game: other windows", game.Where(p => !World(p) && !View(p)), false);
        }
        var selected = current == null ? null : Nodes().FirstOrDefault(n => ((Panel)n.Tag).title == current.title);
        if (selected != null) tree.SelectedNode = selected;
        tree.EndUpdate();
        filling = false;
    }

    /// <summary>After a save: panels.json or the mod's classes may have changed.</summary>
    void RefreshPanels()
    {
        FillMods(); FillTree();
        if (current == null || Nodes().FirstOrDefault(n => ((Panel)n.Tag).title == current.title)?.Tag is not Panel p) return;
        bool same = p.fields.Select(f => f.key + f.label + f.example).SequenceEqual(current.fields.Select(f => f.key + f.label + f.example));
        current = p;
        if (!same) FillFields();
    }

    void PickPanel(Panel p)
    {
        current = p; settings.panel = p.title; settings.Save();
        FillFields();
        Open();
    }

    string Key(Field f) => settings.mod + "/" + current.title + "/" + f.key;

    void FillFields()
    {
        fields.SuspendLayout();
        foreach (Control c in fields.Controls.Cast<Control>().ToList()) c.Dispose();
        fields.Controls.Clear();
        foreach (var f in current.fields)
        {
            var box = new TextBox { Dock = DockStyle.Fill, Text = settings.values.GetValueOrDefault(Key(f), f.example) };
            tips.SetToolTip(box, f.hint);
            var key = Key(f);
            box.TextChanged += (_, _) => { if (box.Text == f.example) settings.values.Remove(key); else settings.values[key] = box.Text; fieldTimer.Stop(); fieldTimer.Start(); };
            fields.Controls.Add(new Label { Text = f.label, AutoSize = true, Anchor = AnchorStyles.Left }); fields.Controls.Add(box);
        }
        fields.ResumeLayout();
    }

    string ScenarioArgs => string.Join(";", new[] { current.fixedArgs }.Concat(current.fields.Select(f => (f.key, v: settings.values.GetValueOrDefault(Key(f), f.example))).Where(f => f.v.Length > 0).Select(f => f.key + "=" + f.v)).Where(a => a.Length > 0));

    // ------------------------------------------------------------------ build and show

    void Watch()
    {
        foreach (var w in watchers) w.Dispose();
        watchers.Clear();
        void Add(string folder, Action dirty)
        {
            if (!Directory.Exists(folder)) return;
            var w = new FileSystemWatcher(folder) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size, SynchronizingObject = this, InternalBufferSize = 65536 };
            void Changed(string path)
            {
                var parts = Path.GetRelativePath(folder, path).Split('\\');
                if (!App.IsSource(path) || parts.SkipLast(1).Any(p => p is "bin" or "obj" or "packages" || p.StartsWith('.'))) return;
                dirty(); saveTimer.Stop(); saveTimer.Start();
            }
            w.Changed += (_, e) => Changed(e.FullPath); w.Created += (_, e) => Changed(e.FullPath); w.Deleted += (_, e) => Changed(e.FullPath); w.Renamed += (_, e) => Changed(e.FullPath);
            w.EnableRaisingEvents = true; watchers.Add(w);
        }
        Add(Path.Combine(App.Scenarios, "Shared"), () => { gameDirty = true; modDirty = true; });
        Add(Path.Combine(App.Scenarios, "Game"), () => gameDirty = true);
        if (Current == null) return;
        Add(Current.Root, () => modDirty = true);
        Add(Current.ProjectDir, () => modDirty = true);
    }

    /// <summary>Builds what changed, then opens the panel in a new view and puts it in place of the old one.</summary>
    async void Open()
    {
        if (!setUp || current == null) return;
        if (busy) { again = true; return; }
        busy = true; Loading(true);
        try { do { again = false; await OpenOnce(); } while (again); }
        catch (Exception e) { ShowErrors(e.ToString()); Say("That did not work, see below."); }
        finally { busy = false; Loading(false); }
    }

    async Task OpenOnce()
    {
        var mod = Current; var panel = current; var start = Stopwatch.StartNew();
        bool own = !panel.InGameScenario, needsMod = mod != null && (!panel.OfGame || settings.showMod);
        var also = needsMod ? Also() : [];
        string error = null;
        if (needsMod && (modDirty || own && !scenarioBuilt || also.Any(x => !alsoBuilt.Contains(x.Folder))))
        {
            bool all = modDirty;
            if (all) alsoBuilt.Clear();
            if (all || own && !scenarioBuilt)
            {
                Say("Building " + mod.title + "...");
                modDirty = false;
                error = await App.BuildMod(mod, own);
                scenarioBuilt = error == null && own;
                if (error != null) modDirty = true;
            }
            foreach (var x in also)
            {
                if (error != null || alsoBuilt.Contains(x.Folder)) continue;
                Say("Building " + x.title + "...");
                error = await App.BuildMod(x, false);
                if (error == null) alsoBuilt.Add(x.Folder);
            }
        }
        if (error == null && !own && gameDirty)
        {
            Say("Building the sample city...");
            gameDirty = false;
            error = await App.BuildGame();
            if (error != null) gameDirty = true;
        }
        if (error != null) { ShowErrors(error); Say("The build failed. The last version that worked is still shown."); return; }
        if (again) return;

        Say("Loading panel " + panel.title.Replace(" - ", ": ") + "...");
        var wanted = new Wanted(needsMod ? mod : null, own ? mod.ScenarioDll : App.GameScenario, needsMod && (panel.OfGame || panel.startMod), string.Join("|", also.Select(x => x.Dll)));
        if (spare != null && (spare.For != wanted || spare.Made != Stamp(wanted) || spare.Process.HasExited)) DropSpare();
        var started = spare ?? StartView(wanted);
        spare = null;
        var (process, next, file) = (started.Process, started.View, started.Status);
        loading.BringToFront();
        File.WriteAllText(started.Order + ".new", ScenarioArgs); File.Move(started.Order + ".new", started.Order);
        while (!File.Exists(file) && !process.HasExited && start.Elapsed.TotalSeconds < 120 && !again) await Task.Delay(15);
        Delete(started.Order);
        if (again || !File.Exists(file))
        {
            Stop(process); next.Dispose();
            if (!again) { Say("The view did not start."); ShowErrors("See " + Path.Combine(App.Live, "logs")); }
            return;
        }

        var (oldProcess, oldView, oldFile) = (viewer, view, statusFile);
        (viewer, view, statusFile) = (process, next, file); statusRead = default;
        next.Enabled = true; next.BringToFront(); FitView();
        if (oldView != null && ActiveControl == oldView) next.Focus();
        Stop(oldProcess); oldView?.Dispose(); Delete(oldFile);
        seconds = start.Elapsed.TotalSeconds;
        Poll();
        Warm(wanted);
    }

    // The next view is started as soon as a panel is open. It makes the city and then waits, so that the next panel opens at once.
    record Wanted(Mod Mod, string Scenario, bool Run, string Also = "");
    record Started(Wanted For, string Made, Process Process, System.Windows.Forms.Panel View, string Status, string Order);
    Started spare;

    static string Stamp(Wanted w) => File.GetLastWriteTimeUtc(w.Scenario).Ticks + "|" + (w.Mod == null ? 0 : File.GetLastWriteTimeUtc(w.Mod.Dll).Ticks) + "|" + string.Concat(w.Also.Split('|').Where(p => p.Length > 0 && File.Exists(p)).Select(p => File.GetLastWriteTimeUtc(p).Ticks + ","));

    Started StartView(Wanted w)
    {
        var next = new ViewPanel { Bounds = host.ClientRectangle, BackColor = host.BackColor, Enabled = false };     // disabled until it is shown, so that it cannot take the keyboard
        host.Controls.Add(next); next.SendToBack();
        var file = Path.Combine(Path.GetTempPath(), "csl-panel-viewer-" + Guid.NewGuid().ToString("N") + ".txt");
        var info = new ProcessStartInfo(App.Viewer) { UseShellExecute = false };
        foreach (var a in ViewerArgs(w.Mod, w.Scenario, "viewer.log", w.Also)) info.ArgumentList.Add(a);
        if (w.Run) info.ArgumentList.Add("-cslRun");
        foreach (var a in new[] { "-cslWait", file + ".open", "-parentHWND", next.Handle.ToString(), "-cslStatus", file, "-screen-width", next.Width.ToString(), "-screen-height", next.Height.ToString() }) info.ArgumentList.Add(a);
        var process = Process.Start(info);
        ViewerJob.Add(process);
        return new Started(w, Stamp(w), process, next, file, file + ".open");
    }

    async void Warm(Wanted w)
    {
        if (!settings.keepSpare) return;
        await Task.Delay(400);
        if (GC.GetGCMemoryInfo().TotalAvailableMemoryBytes < 12L << 30) return;        // a view takes about 1.5 GB
        if (IsDisposed || spare != null || busy && again || viewer == null) return;
        try { spare = StartView(w); } catch (Exception) { }        // then the next panel starts as before
    }

    void DropSpare()
    {
        if (spare == null) return;
        Stop(spare.Process); spare.View.Dispose(); Delete(spare.Status); Delete(spare.Order);
        spare = null;
    }

    double seconds;

    IEnumerable<string> ViewerArgs(Mod mod, string scenario, string log, string also = "")
    {
        yield return "-logFile"; yield return Path.Combine(App.LogFolder(log), log);
        yield return "-cslManaged"; yield return settings.managed;
        yield return "-cslXml"; yield return App.UiXml;
        yield return "-cslScenario"; yield return scenario;
        yield return "-cslScenarioArgs"; yield return ScenarioArgs;
        if (mod != null) { yield return "-cslMod"; yield return mod.Dll; }
        if (mod != null && also.Length > 0) { yield return "-cslAlsoMod"; yield return also; }
    }

    /// <summary>The view writes what goes wrong in the panel to a small file.</summary>
    void Poll()
    {
        if (statusFile == null || busy && statusRead != default) return;
        if (viewer != null && viewer.HasExited) { Say("The view stopped. Press Reopen."); return; }
        try
        {
            var time = File.GetLastWriteTimeUtc(statusFile);
            if (time == statusRead) return;
            var text = File.ReadAllText(statusFile); statusRead = time;
            int line = text.IndexOf('\n'); var found = line < 0 ? "" : text[(line + 1)..];
            bool ready = text.StartsWith("ready");
            ShowErrors(found, !ready);
            Say((ready ? current.title + " opened in " + seconds.ToString("0.0") + " s. Save a file and it opens again." : current.title + " did not open.") + (found.Trim().Length > 0 ? " It reported errors." : ""));
        }
        catch (IOException) { }
    }

    /// <summary>Holds the window of a view and gives it the keyboard, also when the program comes back to the front.</summary>
    sealed class ViewPanel : System.Windows.Forms.Panel
    {
        public ViewPanel() { SetStyle(ControlStyles.Selectable, true); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); var window = FindWindowEx(Handle, 0, null, null); if (window != 0) SetFocus(window); }
    }

    /// <summary>Shortcuts of a mod, such as Ctrl+Q or F7, go to the view also when the list has the keyboard. A text box keeps the ones for editing.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var key = keyData & Keys.KeyCode; bool ctrl = (keyData & Keys.Control) != 0, alt = (keyData & Keys.Alt) != 0, text = ActiveControl is TextBoxBase;
        bool shortcut = !alt && (ctrl ? key is >= Keys.A and <= Keys.Z && !(text && key is Keys.A or Keys.C or Keys.V or Keys.X or Keys.Y or Keys.Z) || key == Keys.ControlKey && !text : key is >= Keys.F1 and <= Keys.F12);
        if (!shortcut || view == null || !view.Enabled || view.ContainsFocus || view.Focused) return base.ProcessCmdKey(ref msg, keyData);
        var window = FindWindowEx(view.Handle, 0, null, null);
        if (window == 0) return base.ProcessCmdKey(ref msg, keyData);
        view.Focus();
        if (ctrl && key != Keys.ControlKey) PostMessage(window, 0x100, (nint)Keys.ControlKey, 0x1D0001);       // WM_KEYDOWN: this press came before the view had the keyboard
        PostMessage(window, 0x100, (nint)key, (nint)(MapVirtualKey((uint)key, 0) << 16 | 1));
        return true;
    }

    void FitView()
    {
        if (view == null) return;
        view.Bounds = host.ClientRectangle;
        var window = FindWindowEx(view.Handle, 0, null, null);
        if (window == 0) return;
        MoveWindow(window, 0, 0, view.Width, view.Height, true);
        SendMessage(window, 6, 1, 0);       // WM_ACTIVATE: a Unity window inside another one ignores the mouse without it
    }

    static void Stop(Process p) { try { if (p != null && !p.HasExited) p.Kill(); } catch (Exception) { } }
    static void Delete(string file) { try { if (file != null) File.Delete(file); } catch (IOException) { } }

    // ------------------------------------------------------------------ buttons

    void AddMod()
    {
        using var pick = new OpenFileDialog { Title = "Select the mod's project file", Filter = "C# project|*.csproj" };
        if (pick.ShowDialog(this) != DialogResult.OK) return;
        var problem = Mod.Add(pick.FileName, out var folder);
        if (problem != null) MessageBox.Show(this, problem, Text);
        settings.mod = folder; settings.panel = "";
        FillMods(); PickMod();
    }

    async void SavePicture()
    {
        if (!setUp || current == null || busy) return;
        using var pick = new SaveFileDialog { Filter = "Picture|*.png", FileName = current.title + ".png" };
        if (pick.ShowDialog(this) != DialogResult.OK) return;
        busy = true;
        Say("Making the picture...");
        try { await WritePicture(pick.FileName); }
        catch (Exception e) { ShowErrors(e.ToString()); Say("The picture could not be saved, see below."); }
        finally { busy = false; }
        if (again) Open();      // another panel was picked in the meantime
    }

    async Task WritePicture(string target)
    {
        var full = Path.Combine(Path.GetTempPath(), "csl-panel-viewer-picture.png");
        var crop = Path.ChangeExtension(full, ".panel.png");
        Delete(full);
        Delete(crop);
        bool withMod = Current != null && (!current.OfGame || settings.showMod);
        bool run = Current != null && (current.OfGame ? settings.showMod : current.startMod);
        var scenario = current.InGameScenario ? App.GameScenario : Current.ScenarioDll;
        var also = withMod ? string.Join("|", Also().Select(x => x.Dll)) : "";
        var info = new ProcessStartInfo(App.Viewer) { UseShellExecute = false };
        foreach (var a in ViewerArgs(withMod ? Current : null, scenario, "picture.log", also)) info.ArgumentList.Add(a);
        foreach (var a in new[] { "-batchmode", "-cslOut", full }) info.ArgumentList.Add(a);
        if (run) info.ArgumentList.Add("-cslRun");
        try
        {
            using (var p = Process.Start(info)) await p.WaitForExitAsync();
            var made = File.Exists(crop) ? crop : full;
            if (!File.Exists(made)) { Say("The picture could not be made."); return; }
            File.Copy(made, target, true);
            Say("Saved " + target);
        }
        finally
        {
            Delete(full);
            Delete(crop);
            Delete(Path.ChangeExtension(full, ".txt"));
        }
    }

    void OpenFiles()
    {
        if (Current == null || current?.OfGame == true) { Explore(Path.Combine(App.Scenarios, "Shared", "Samples.cs")); return; }
        if (Current.Scenario == null && MessageBox.Show(this, "Make a Scenario.cs for this mod? It is only needed for panels that need data of their own, such as a certain building.", Text, MessageBoxButtons.YesNo) == DialogResult.Yes) Current.AddScenario();
        Explore(Path.Combine(Current.Root, "panels.json"));
    }

    static void Explore(string file) => Process.Start("explorer.exe", "/select,\"" + file + "\"");

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowEx(nint parent, nint after, string cls, string title);
    [DllImport("user32.dll")] static extern nint SetFocus(nint window);
    [DllImport("user32.dll")] static extern bool PostMessage(nint window, uint message, nint w, nint l);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll")] static extern nint SendMessage(nint window, uint message, nint w, nint l);
    [DllImport("user32.dll")] static extern bool MoveWindow(nint window, int x, int y, int w, int h, bool repaint);
}
