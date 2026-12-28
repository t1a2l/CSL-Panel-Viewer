namespace CSLPanelViewer;

/// <summary>Remembers what was changed since it was built, and builds only that.</summary>
sealed class ChangedBuilds
{
    readonly HashSet<string> othersBuilt = [];
    bool cityChanged = true;
    bool modChanged = true;
    bool scenarioBuilt;

    public void CityChanged() => cityChanged = true;

    public void CityBuilt() => cityChanged = false;

    public void ModChanged() => modChanged = true;

    public void OtherModPicked()
    {
        modChanged = true;
        scenarioBuilt = false;
    }

    /// <summary>Builds what a panel needs: the mod with those that are loaded next to it, and the mod's own scenario or the sample city.
    /// Returns an error, or null.</summary>
    public async Task<string> Build(Mod mod, List<Mod> others, bool ownScenario, Action<string> say)
    {
        var error = mod == null ? null : await BuildMods(mod, others, ownScenario, say);
        if (error != null || ownScenario || !cityChanged) return error;
        say("Building the sample city...");
        cityChanged = false;      // before the build: a file can be saved again while it runs
        error = await Builder.BuildGame();
        if (error != null) cityChanged = true;
        return error;
    }

    async Task<string> BuildMods(Mod mod, List<Mod> others, bool ownScenario, Action<string> say)
    {
        if (modChanged) othersBuilt.Clear();
        if (modChanged || ownScenario && !scenarioBuilt)
        {
            say("Building " + mod.title + "...");
            modChanged = false;
            var error = await Builder.BuildMod(mod, ownScenario);
            scenarioBuilt = error == null && ownScenario;
            if (error != null)
            {
                modChanged = true;
                return error;
            }
        }
        foreach (var other in others.Where(o => !othersBuilt.Contains(o.Folder)))
        {
            say("Building " + other.title + "...");
            var error = await Builder.BuildMod(other, false);
            if (error != null) return error;
            othersBuilt.Add(other.Folder);
        }
        return null;
    }
}
