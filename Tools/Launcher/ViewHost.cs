using System.Diagnostics;

namespace CSLPanelViewer;

enum ShowResult { Opened, Interrupted, NotStarted }

/// <summary>What the view says about the panel: whether it opened, and the errors.</summary>
record ViewStatus(bool Ready, string Errors);

/// <summary>The place in the window where the panel is shown. The panel itself runs in Viewer.exe, whose window is put in here.</summary>
sealed class ViewHost : System.Windows.Forms.Panel
{
    readonly Settings settings;
    readonly Func<bool> interrupted;
    readonly Label loading = new()
    {
        AutoSize = false,
        Size = new Size(360, 70),
        TextAlign = ContentAlignment.MiddleCenter,
        BackColor = Color.FromArgb(52, 60, 76),
        ForeColor = Color.White,
        Font = new Font("Segoe UI", 12f),
        Visible = false,
    };

    View current;
    View spare;
    DateTime statusTime;
    bool stoppedHere;

    /// <summary>One start of Viewer.exe. It makes the city, waits for the order file, opens the panel that this names, and then writes the status file.</summary>
    record View(ViewRequest Request, string Stamp, Process Process, ViewPanel Holder, string StatusFile)
    {
        public string OrderFile => StatusFile + ".open";

        public void Close()
        {
            ViewerProcess.Stop(Process);
            Holder.Dispose();
            TempFile.Delete(StatusFile);
            TempFile.Delete(OrderFile);
        }
    }

    /// <summary>Holds the window of a view and gives it the keyboard, also when the program comes back to the front.</summary>
    sealed class ViewPanel : System.Windows.Forms.Panel
    {
        public ViewPanel()
        {
            SetStyle(ControlStyles.Selectable, true);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            var window = Native.ChildOf(this);
            if (window != 0) Native.Focus(window);
        }
    }

    /// <summary>The second argument tells whether something else is to be shown by now, so that what is being started can be given up.</summary>
    public ViewHost(Settings settings, Func<bool> interrupted)
    {
        this.settings = settings;
        this.interrupted = interrupted;
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(33, 38, 48);
        Controls.Add(loading);
    }

    /// <summary>The view ended by itself.</summary>
    public bool HasStopped => current != null && !stoppedHere && current.Process.HasExited;

    /// <summary>Whether the status of the view that is shown was read already.</summary>
    public bool StatusSeen => statusTime != default;

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Fit();
        if (loading.Visible) CenterLoading();
    }

    // ---------------------------------------------------------------- the text while a panel loads

    public void ShowLoading()
    {
        loading.Visible = true;
        loading.Text = "Loading panel...";
        CenterLoading();
        loading.BringToFront();
    }

    public void HideLoading() => loading.Visible = false;

    public void Say(string text)
    {
        if (loading.Visible) loading.Text = text;
    }

    void CenterLoading() => loading.Location = new Point((Width - loading.Width) / 2, (Height - loading.Height) / 2);

    // ---------------------------------------------------------------- views

    /// <summary>Opens a panel in a new view and puts it in place of the old one, which is shown until then.</summary>
    public async Task<ShowResult> Show(ViewRequest request, string scenarioArgs)
    {
        var next = TakeSpare(request) ?? Start(request, scenarioArgs);
        loading.BringToFront();
        // written under another name first, so that the view never reads half of it
        File.WriteAllText(next.OrderFile + ".new", scenarioArgs);
        File.Move(next.OrderFile + ".new", next.OrderFile);
        var wait = Stopwatch.StartNew();
        while (!File.Exists(next.StatusFile) && !next.Process.HasExited && wait.Elapsed.TotalSeconds < 120 && !interrupted()) await Task.Delay(15);
        if (interrupted() || !File.Exists(next.StatusFile))
        {
            next.Close();
            return interrupted() ? ShowResult.Interrupted : ShowResult.NotStarted;
        }
        TempFile.Delete(next.OrderFile);
        PutInFront(next);
        MakeSpare(request, scenarioArgs);
        return ShowResult.Opened;
    }

    View Start(ViewRequest request, string scenarioArgs)
    {
        // disabled until it is shown, so that it cannot take the keyboard
        var holder = new ViewPanel { Bounds = ClientRectangle, BackColor = BackColor, Enabled = false };
        Controls.Add(holder);
        holder.SendToBack();
        var statusFile = Path.Combine(Path.GetTempPath(), "csl-panel-viewer-" + Guid.NewGuid().ToString("N") + ".txt");
        var stamp = request.Stamp();
        var process = ViewerProcess.Start(request, settings.managed, scenarioArgs, "viewer.log",
            "-cslWait", statusFile + ".open", "-cslStatus", statusFile, "-parentHWND", holder.Handle.ToString(),
            "-screen-width", holder.Width.ToString(), "-screen-height", holder.Height.ToString());
        ViewerJob.Add(process);
        return new View(request, stamp, process, holder, statusFile);
    }

    void PutInFront(View next)
    {
        var old = current;
        current = next;
        statusTime = default;
        stoppedHere = false;
        next.Holder.Enabled = true;
        next.Holder.BringToFront();
        Fit();
        if (old == null) return;
        if (FindForm().ActiveControl == old.Holder) next.Holder.Focus();
        old.Close();
    }

    /// <summary>Makes the window of the view as large as this place.</summary>
    public void Fit()
    {
        if (current == null) return;
        current.Holder.Bounds = ClientRectangle;
        var window = Native.ChildOf(current.Holder);
        if (window == 0) return;
        Native.Move(window, current.Holder.Size);
        Native.Activate(window);
    }

    /// <summary>What the view wrote about the panel, or null when there is nothing new.</summary>
    public ViewStatus ReadStatus()
    {
        if (current == null) return null;
        try
        {
            var time = File.GetLastWriteTimeUtc(current.StatusFile);
            if (time == statusTime) return null;
            var text = File.ReadAllText(current.StatusFile);
            statusTime = time;
            int line = text.IndexOf('\n');
            return new ViewStatus(text.StartsWith("ready"), line < 0 ? "" : text[(line + 1)..]);
        }
        catch (IOException)
        {
            return null;      // the view is writing it, so the next time
        }
    }

    /// <summary>Gives a key to the view, and the keyboard with it. False when there is no view, or when it has the keyboard already.</summary>
    public bool PressKey(Keys key, bool withControl)
    {
        if (current == null || !current.Holder.Enabled || current.Holder.ContainsFocus || current.Holder.Focused) return false;
        var window = Native.ChildOf(current.Holder);
        if (window == 0) return false;
        current.Holder.Focus();
        if (withControl) Native.PressKey(window, Keys.ControlKey);      // this press came before the view had the keyboard
        Native.PressKey(window, key);
        return true;
    }

    public void StopAll()
    {
        StopCurrent();
        DropSpare();
    }

    /// <summary>Stops the view, for example to copy files that it uses. Its last picture stays.</summary>
    public void StopCurrent()
    {
        stoppedHere = true;
        ViewerProcess.Stop(current?.Process);
    }

    // ---------------------------------------------------------------- the spare view, started as soon as a panel is open so that the next panel opens at once

    async void MakeSpare(ViewRequest request, string scenarioArgs)
    {
        if (!settings.keepSpare) return;
        await Task.Delay(400);
        const long enough = 12L << 30;      // a view takes about 1.5 GB
        if (GC.GetGCMemoryInfo().TotalAvailableMemoryBytes < enough) return;
        if (IsDisposed || spare != null || interrupted() || stoppedHere) return;
        try
        {
            spare = Start(request, scenarioArgs);
        }
        catch (Exception e)
        {
            Debug.WriteLine("No spare view: " + e);      // then the next panel starts as without it
        }
    }

    /// <summary>The spare view, when it was started for the same and nothing was built since.</summary>
    View TakeSpare(ViewRequest request)
    {
        if (spare != null && (spare.Request != request || spare.Stamp != request.Stamp() || spare.Process.HasExited)) DropSpare();
        var taken = spare;
        spare = null;
        return taken;
    }

    void DropSpare()
    {
        spare?.Close();
        spare = null;
    }
}
