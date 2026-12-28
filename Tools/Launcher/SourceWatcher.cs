namespace CSLPanelViewer;

/// <summary>Tells when source files were saved. Several saves shortly after each other count as one.</summary>
sealed class SourceWatcher(Form owner)
{
    readonly List<FileSystemWatcher> watchers = [];
    readonly System.Windows.Forms.Timer quiet = new() { Interval = 350 };

    /// <summary>Calls this a moment after the last save.</summary>
    public void WhenSaved(Action act) => quiet.Tick += (_, _) =>
    {
        quiet.Stop();
        act();
    };

    public void Clear()
    {
        foreach (var watcher in watchers) watcher.Dispose();
        watchers.Clear();
    }

    /// <summary>Watches a folder with everything in it, and calls this at once for each source file that changes.</summary>
    public void Add(string folder, Action changed)
    {
        if (!Directory.Exists(folder)) return;
        var watcher = new FileSystemWatcher(folder)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            SynchronizingObject = owner,
            InternalBufferSize = 65536,
        };
        void Handle(object sender, FileSystemEventArgs e)
        {
            if (!SourceFiles.IsSource(e.FullPath) || SourceFiles.IsInOtherFolder(folder, e.FullPath)) return;
            changed();
            quiet.Stop();
            quiet.Start();
        }
        watcher.Changed += Handle;
        watcher.Created += Handle;
        watcher.Deleted += Handle;
        watcher.Renamed += Handle;
        watcher.EnableRaisingEvents = true;
        watchers.Add(watcher);
    }
}
