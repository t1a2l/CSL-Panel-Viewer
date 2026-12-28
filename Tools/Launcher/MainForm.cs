using System.Diagnostics;

namespace CSLPanelViewer;

/// <summary>The window: the list of panels on the left, and the panel that is picked on the right.</summary>
public class MainForm : Form
{
    readonly string[] args;
    readonly Settings settings = Settings.Load();
    readonly ChangedBuilds builds = new();
    readonly SourceWatcher watcher;

    readonly ComboBox mods = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    readonly TextBox search = new() { PlaceholderText = "Search panels", Dock = DockStyle.Fill };
    readonly PanelTree tree = new();
    readonly TableLayoutPanel fields = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
    readonly CheckBox showMod = new() { Text = "Show the mod's changes on game panels", AutoSize = true };
    readonly Button more = new() { Text = "Load more mods...", AutoSize = true, Margin = new Padding(0, 3, 4, 3) };
    readonly ViewHost view;
    readonly Label status = new() { Dock = DockStyle.Bottom, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 0, 0) };
    readonly Button problems = new() { Dock = DockStyle.Right, AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Color.Firebrick, Visible = false };

    readonly TextBox errors = new()
    {
        Dock = DockStyle.Bottom,
        Height = 150,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        Visible = false,
        BackColor = Color.FromArgb(255, 240, 238),
        Font = new Font("Consolas", 9f),
    };

    readonly ToolTip tips = new();
    readonly System.Windows.Forms.Timer typing = new() { Interval = 600 };
    readonly System.Windows.Forms.Timer poll = new() { Interval = 500 };

    Panel current;
    bool setUp;             // the game was found and read
    bool busy;              // building, opening or saving a picture
    bool again;             // something else was asked for while busy
    bool filling;           // the list of mods is being made, nobody picks one
    double seconds;         // how long the panel took to open

    public MainForm(string[] args)
    {
        this.args = args;
        view = new ViewHost(settings, () => again);
        watcher = new SourceWatcher(this);
        Text = "CSL Panel Viewer";
        Size = new Size(1500, 900);
        MinimumSize = new Size(800, 500);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        MakeLayout();
        ConnectEvents();
    }

    // ---------------------------------------------------------------- the window

    void MakeLayout()
    {
        var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, Size = ClientSize, SplitterDistance = 340 };
        split.Panel1.Controls.Add(MakeLeftSide());
        split.Panel2.Controls.Add(view);
        split.Panel2.Controls.Add(errors);
        split.Panel2.Controls.Add(status);
        status.Controls.Add(problems);
        problems.FlatAppearance.BorderSize = 0;
        Controls.Add(split);
    }

    TableLayoutPanel MakeLeftSide()
    {
        var top = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.Controls.Add(mods);
        top.Controls.Add(MakeButton("Add a mod...", AddMod, "Select the project file (.csproj) of your mod"));

        fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tips.SetToolTip(more, "Mods that are loaded together with the chosen one, as in the game: each changes the game's panels with its own patches");

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty };
        buttons.Controls.Add(MakeButton("Reopen", Open, "Opens the panel again with fresh data"));
        buttons.Controls.Add(MakeButton("Save picture...", SavePicture, "Writes the panel to a PNG file"));
        buttons.Controls.Add(MakeButton("Files", OpenFiles,
            "The files that decide what the panels show: panels.json and Scenario.cs for a mod, Samples.cs for the game"));
        buttons.Controls.Add(MakeButton("Setup", () => RunSetup(true), "Reads the game again, for example after a game update"));

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(6) };
        foreach (var part in new Control[] { top, search, tree, fields, showMod, more, buttons })
        {
            left.RowStyles.Add(new RowStyle(part == tree ? SizeType.Percent : SizeType.AutoSize, 100));
            left.Controls.Add(part);
        }
        return left;
    }

    Button MakeButton(string text, Action click, string tip)
    {
        var button = new Button { Text = text, AutoSize = true, Margin = new Padding(0, 3, 4, 3) };
        button.Click += (_, _) => click();
        tips.SetToolTip(button, tip);
        return button;
    }

    void ConnectEvents()
    {
        showMod.Checked = settings.showMod;
        showMod.CheckedChanged += (_, _) => ShowModChanged();
        mods.SelectedIndexChanged += (_, _) => ModSelected();
        more.Click += (_, _) => PickMore();
        search.TextChanged += (_, _) => FillTree();
        tree.PanelPicked += PickPanel;
        problems.Click += (_, _) => ToggleErrors();
        typing.Tick += (_, _) => TypingDone();
        watcher.WhenSaved(SourceSaved);
        poll.Tick += (_, _) => ReadStatus();
        poll.Start();
        Activated += (_, _) => view.Fit();
        Shown += (_, _) => Begin();
        FormClosed += (_, _) => view.StopAll();
    }

    void Say(string text)
    {
        status.Text = text;
        view.Say(text);
    }

    /// <summary>A failed build opens the box with errors. Errors of a panel that did open only show a button, so that they do not take its
    /// place.</summary>
    void ShowErrors(string text, bool open = true)
    {
        bool wasOpen = errors.Visible && errors.Text.Length > 0;
        text = (text ?? "").Trim().ReplaceLineEndings("\r\n");
        if (errors.Text != text) errors.Text = text;
        problems.Visible = text.Length > 0;
        errors.Visible = text.Length > 0 && (open || wasOpen);
        NameErrorButton();
    }

    void ToggleErrors()
    {
        errors.Visible = !errors.Visible;
        NameErrorButton();
    }

    void NameErrorButton() => problems.Text = errors.Visible ? "Hide errors" : "Show errors";

    /// <summary>Shortcuts of a mod, such as Ctrl+Q or F7, go to the view also when the list has the keyboard.
    /// A text box keeps the ones for editing.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        bool control = keyData.HasFlag(Keys.Control);
        bool isShortcut = control ? IsControlShortcut(key, ActiveControl is TextBoxBase) : key is >= Keys.F1 and <= Keys.F12;
        if (isShortcut && !keyData.HasFlag(Keys.Alt) && view.PressKey(key, control && key != Keys.ControlKey)) return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }

    static bool IsControlShortcut(Keys key, bool inTextBox)
    {
        if (key == Keys.ControlKey) return !inTextBox;
        bool isEditing = key is Keys.A or Keys.C or Keys.V or Keys.X or Keys.Y or Keys.Z;
        return key is >= Keys.A and <= Keys.Z && !(inTextBox && isEditing);
    }

    // ---------------------------------------------------------------- start and setup

    void Begin()
    {
        settings.mod = Option("--mod") ?? settings.mod;
        settings.panel = Option("--panel") ?? settings.panel;
        FillMods();
        RunSetup(false);
    }

    string Option(string name)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    async void RunSetup(bool readAgain)
    {
        if (busy) return;
        if (!FindGame())
        {
            Say("Press Setup and select the folder of Cities: Skylines.");
            return;
        }
        busy = true;
        bool done = readAgain || !GameSetup.IsDone(settings) ? await ReadGame() : await ReadRoad();
        busy = false;
        if (!done) return;
        setUp = true;
        PickMod();
    }

    bool FindGame()
    {
        if (GameSetup.IsGame(settings.managed)) return true;
        settings.managed = GameSetup.FindGame() ?? AskForGame() ?? "";
        return settings.managed.Length > 0;
    }

    string AskForGame()
    {
        using var pick = new FolderBrowserDialog
        {
            Description = "Cities: Skylines was not found. Select the folder of the game (Cities_Skylines).",
            UseDescriptionForTitle = true,
        };
        if (pick.ShowDialog(this) != DialogResult.OK) return null;
        return new[] { "", "Managed", @"Cities_Data\Managed" }.Select(p => Path.Combine(pick.SelectedPath, p)).FirstOrDefault(GameSetup.IsGame);
    }

    async Task<bool> ReadGame()
    {
        UseWaitCursor = true;
        view.StopAll();
        string error;
        try
        {
            error = await GameSetup.Run(settings, Say);
        }
        catch (Exception e)
        {
            error = e.Message;
        }
        UseWaitCursor = false;
        ShowErrors(error);
        if (error != null)
        {
            Say("Setup did not finish. Solve the problem below and press Setup again.");
            return false;
        }
        builds.CityBuilt();
        return true;
    }

    async Task<bool> ReadRoad()
    {
        try
        {
            await GameSetup.ReadRoad(settings, Say);
        }
        catch (Exception e)
        {
            Debug.WriteLine("No road: " + e);      // the junction is grey then, everything else works
        }
        return true;
    }

    // ---------------------------------------------------------------- mods

    Mod CurrentMod => mods.SelectedItem as Mod;

    IEnumerable<Mod> OtherMods => mods.Items.OfType<Mod>().Where(m => m.Folder != CurrentMod?.Folder);

    /// <summary>The mods that are loaded next to the chosen one.</summary>
    List<Mod> ModsNextToIt => CurrentMod == null ? [] : OtherMods.Where(m => settings.also.Contains(m.Folder)).ToList();

    void FillMods()
    {
        filling = true;
        mods.Items.Clear();
        mods.Items.Add("No mod, only the game's panels");
        var all = Mod.All(out var problem);
        foreach (var mod in all) mods.Items.Add(mod);
        if (problem != null) ShowErrors(problem);
        mods.SelectedItem = mods.Items.OfType<Mod>().FirstOrDefault(m => m.Folder == settings.mod) ?? mods.Items[0];
        filling = false;
    }

    void ModSelected()
    {
        if (!filling) PickMod();
    }

    void PickMod()
    {
        settings.mod = CurrentMod?.Folder ?? "";
        settings.also = settings.also.Where(f => f != settings.mod).ToArray();
        builds.OtherModPicked();
        showMod.Visible = CurrentMod != null;
        more.Visible = CurrentMod != null;
        NameMoreButton();
        FillTree();
        WatchSources();
        var panel = tree.SelectOrFirst(settings.panel);
        if (panel != null) PickPanel(panel);
    }

    void AddMod()
    {
        using var pick = new OpenFileDialog { Title = "Select the mod's project file", Filter = "C# project|*.csproj" };
        if (pick.ShowDialog(this) != DialogResult.OK) return;
        var problem = Mod.Add(pick.FileName, out var folder);
        if (problem != null) MessageBox.Show(this, problem, Text);
        settings.mod = folder;
        settings.panel = "";
        FillMods();
        PickMod();
    }

    void PickMore()
    {
        using var dialog = new MoreModsDialog(CurrentMod, OtherMods, settings.also) { Font = Font };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        settings.also = dialog.Picked;
        settings.Save();
        NameMoreButton();
        builds.ModChanged();
        Open();
    }

    void NameMoreButton() => more.Text = ModsNextToIt.Count == 0 ? "Load more mods..." : "More mods (" + ModsNextToIt.Count + ")...";

    void ShowModChanged()
    {
        settings.showMod = showMod.Checked;
        settings.Save();
        if (current?.OfGame == true) Open();
    }

    void OpenFiles()
    {
        var mod = CurrentMod;
        if (mod == null || current?.OfGame == true)
        {
            Explore(Path.Combine(App.Scenarios, "Shared", "Samples.cs"));
            return;
        }
        const string question = "Make a Scenario.cs for this mod? It is only needed for panels that need data of their own, such as a certain building.";
        if (mod.Scenario == null && MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo) == DialogResult.Yes) mod.AddScenario();
        Explore(Path.Combine(mod.Root, "panels.json"));
    }

    static void Explore(string file) => Process.Start("explorer.exe", "/select,\"" + file + "\"");

    // ---------------------------------------------------------------- panels and their fields

    void FillTree() => tree.Fill(CurrentMod, search.Text, current);

    void PickPanel(Panel panel)
    {
        current = panel;
        settings.panel = panel.title;
        settings.Save();
        FillFields();
        Open();
    }

    string KeyOf(Field field) => settings.mod + "/" + current.title + "/" + field.key;

    string ValueOf(Field field) => settings.values.GetValueOrDefault(KeyOf(field), field.example);

    void FillFields()
    {
        fields.SuspendLayout();
        foreach (var old in fields.Controls.Cast<Control>().ToList()) old.Dispose();
        fields.Controls.Clear();
        foreach (var field in current.fields)
        {
            var box = new TextBox { Dock = DockStyle.Fill, Text = ValueOf(field) };
            tips.SetToolTip(box, field.hint);
            var key = KeyOf(field);
            box.TextChanged += (_, _) => FieldChanged(key, box.Text, field.example);
            fields.Controls.Add(new Label { Text = field.label, AutoSize = true, Anchor = AnchorStyles.Left });
            fields.Controls.Add(box);
        }
        fields.ResumeLayout();
    }

    void FieldChanged(string key, string text, string example)
    {
        if (text == example) settings.values.Remove(key);
        else settings.values[key] = text;
        typing.Stop();
        typing.Start();
    }

    void TypingDone()
    {
        typing.Stop();
        settings.Save();
        Open();
    }

    /// <summary>"panel=HotelWorldInfoPanel;fill=60": what the panel always needs, then the fields that are not empty.</summary>
    string ScenarioArgs
    {
        get
        {
            var values = current.fields.Where(f => ValueOf(f).Length > 0).Select(f => f.key + "=" + ValueOf(f));
            return string.Join(";", values.Prepend(current.fixedArgs).Where(a => a.Length > 0));
        }
    }

    // ---------------------------------------------------------------- build and show

    void WatchSources()
    {
        watcher.Clear();
        watcher.Add(Path.Combine(App.Scenarios, "Shared"), () =>
        {
            builds.CityChanged();
            builds.ModChanged();
        });
        watcher.Add(Path.Combine(App.Scenarios, "Game"), builds.CityChanged);
        if (CurrentMod == null) return;
        watcher.Add(CurrentMod.Root, builds.ModChanged);
        watcher.Add(CurrentMod.ProjectDir, builds.ModChanged);
    }

    /// <summary>After a save panels.json or the mod's classes may have changed too.</summary>
    void SourceSaved()
    {
        FillMods();
        FillTree();
        var panel = current == null ? null : tree.Find(current.title);
        if (panel != null)
        {
            bool sameFields = panel.fields.Select(Describe).SequenceEqual(current.fields.Select(Describe));
            current = panel;
            if (!sameFields) FillFields();
        }
        Open();
    }

    static string Describe(Field field) => field.key + field.label + field.example;

    /// <summary>Builds what changed, then opens the panel in a new view and puts it in place of the old one.</summary>
    async void Open()
    {
        if (!setUp || current == null) return;
        if (busy)
        {
            again = true;
            return;
        }
        busy = true;
        view.ShowLoading();
        try
        {
            do
            {
                again = false;
                await OpenOnce();
            }
            while (again);
        }
        catch (Exception e)
        {
            ShowErrors(e.ToString());
            Say("That did not work, see below.");
        }
        finally
        {
            busy = false;
            view.HideLoading();
        }
    }

    async Task OpenOnce()
    {
        var time = Stopwatch.StartNew();
        var error = await builds.Build(NeedsMod ? CurrentMod : null, NeedsMod ? ModsNextToIt : [], !current.InGameScenario, Say);
        if (error != null)
        {
            ShowErrors(error);
            Say("The build failed. The last version that worked is still shown.");
            return;
        }
        if (again) return;

        Say("Loading panel " + current.title.Replace(" - ", ": ") + "...");
        var result = await view.Show(MakeRequest(), ScenarioArgs);
        if (result == ShowResult.NotStarted)
        {
            Say("The view did not start.");
            ShowErrors("See " + Path.Combine(App.Live, "logs"));
        }
        if (result != ShowResult.Opened) return;
        seconds = time.Elapsed.TotalSeconds;
        ReadStatus();
    }

    /// <summary>The mod's own panels always need it, the game's only to show what the mod changes on them.</summary>
    bool NeedsMod => CurrentMod != null && (!current.OfGame || settings.showMod);

    ViewRequest MakeRequest()
    {
        var mod = NeedsMod ? CurrentMod : null;
        var scenario = current.InGameScenario ? App.GameScenario : CurrentMod.ScenarioDll;
        var others = NeedsMod ? string.Join("|", ModsNextToIt.Select(m => m.Dll)) : "";
        return new ViewRequest(mod, scenario, NeedsMod && (current.OfGame || current.startMod), others);
    }

    /// <summary>The view writes what goes wrong in the panel to a small file, also later.</summary>
    void ReadStatus()
    {
        if (busy && view.StatusSeen) return;
        if (view.HasStopped)
        {
            Say("The view stopped. Press Reopen.");
            return;
        }
        var news = view.ReadStatus();
        if (news == null) return;
        ShowErrors(news.Errors, !news.Ready);
        var text = news.Ready ? " opened in " + seconds.ToString("0.0") + " s. Save a file and it opens again." : " did not open.";
        Say(current.title + text + (news.Errors.Trim().Length > 0 ? " It reported errors." : ""));
    }

    async void SavePicture()
    {
        if (!setUp || current == null || busy) return;
        using var pick = new SaveFileDialog { Filter = "Picture|*.png", FileName = current.title + ".png" };
        if (pick.ShowDialog(this) != DialogResult.OK) return;
        busy = true;
        Say("Making the picture...");
        try
        {
            bool saved = await ViewerProcess.SavePicture(MakeRequest(), settings.managed, ScenarioArgs, pick.FileName);
            Say(saved ? "Saved " + pick.FileName : "The picture could not be made.");
        }
        catch (Exception e)
        {
            ShowErrors(e.ToString());
            Say("The picture could not be saved, see below.");
        }
        finally
        {
            busy = false;
        }
        if (again) Open();      // another panel was picked in the meantime
    }
}
