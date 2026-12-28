namespace CSLPanelViewer;

/// <summary>Which files belong to the source of a mod.</summary>
static class SourceFiles
{
    public static bool IsSource(string file) =>
        Path.GetExtension(file).ToLowerInvariant() is ".cs" or ".csproj" or ".png" or ".xml" or ".csv" or ".json" or ".props" or ".resx";

    /// <summary>Folders with what a build or another program made, and hidden ones such as .git.</summary>
    public static bool IsOtherFolder(string name) => name is "bin" or "obj" or "packages" || name.StartsWith('.');

    /// <summary>Whether a file below the root is in one of those folders.</summary>
    public static bool IsInOtherFolder(string root, string file) => Path.GetRelativePath(root, file).Split('\\').SkipLast(1).Any(IsOtherFolder);

    public static IEnumerable<string> In(string folder)
    {
        var own = Directory.GetFiles(folder).Where(IsSource);
        return own.Concat(Directory.GetDirectories(folder).Where(f => !IsOtherFolder(Path.GetFileName(f))).SelectMany(In));
    }
}
