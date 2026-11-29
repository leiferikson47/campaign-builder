namespace CampaignBuilder.LeakCheck;

/// <summary>
/// The CB_GUARD_EDITS setting: "*" allows edits to every guard path; otherwise a ;-separated
/// list in the guard-path syntax. Unset or empty allows none.
/// </summary>
public sealed class GuardEdits
{
    private readonly bool _allowsAll;
    private readonly GuardPaths _paths;

    private GuardEdits(bool allowsAll, GuardPaths paths)
    {
        _allowsAll = allowsAll;
        _paths = paths;
    }

    public static GuardEdits Parse(string? setting)
    {
        string trimmed = setting?.Trim() ?? string.Empty;
        if (trimmed == "*")
        {
            return new GuardEdits(true, new GuardPaths([]));
        }

        string[] entries = trimmed.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new GuardEdits(false, new GuardPaths(entries));
    }

    /// <summary>True if this session may edit the repo path (which starts with /).</summary>
    public bool Allows(string repoPath) => _allowsAll || _paths.FindMatch(repoPath) is not null;
}
