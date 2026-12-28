namespace CSLPanelViewer;

/// <summary>Asks which mods are loaded next to the chosen one.</summary>
sealed class MoreModsDialog : Form
{
    readonly CheckedListBox list = new() { Dock = DockStyle.Fill, CheckOnClick = true };

    public MoreModsDialog(Mod chosen, IEnumerable<Mod> others, string[] picked)
    {
        Text = "Load more mods";
        Size = new Size(420, 380);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        foreach (var mod in others) list.Items.Add(mod, picked.Contains(mod.Folder));
        var note = new Label
        {
            Text = "These are loaded together with " + chosen.title + ".",
            Dock = DockStyle.Top,
            Height = 28,
            Padding = new Padding(6, 6, 0, 0),
        };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 90 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90 };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        Controls.Add(list);
        Controls.Add(note);
        Controls.Add(buttons);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    /// <summary>The folders of the mods that are ticked.</summary>
    public string[] Picked => list.CheckedItems.OfType<Mod>().Select(m => m.Folder).ToArray();
}
