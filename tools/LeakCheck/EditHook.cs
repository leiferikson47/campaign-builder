using System.Text.Json;

namespace CampaignBuilder.LeakCheck;

/// <summary>
/// The Claude Code hook for file edits (Edit, Write and NotebookEdit). It blocks new text that
/// has a hit, and an edit to a guard path unless CB_GUARD_EDITS allows it. Creating a new file
/// under /tests/ is always allowed.
/// </summary>
public sealed class EditHook
{
    private static readonly HashSet<string> NotNewText = new(StringComparer.Ordinal) { "file_path", "notebook_path", "old_string" };

    private readonly string _repoRoot;
    private readonly Matcher _matcher;
    private readonly GuardPaths _guardPaths;
    private readonly GuardEdits _guardEdits;

    public EditHook(string repoRoot, Matcher matcher, GuardPaths guardPaths, GuardEdits guardEdits)
    {
        _repoRoot = Path.GetFullPath(repoRoot);
        _matcher = matcher;
        _guardPaths = guardPaths;
        _guardEdits = guardEdits;
    }

    public HookDecision Evaluate(string toolName, JsonElement toolInput)
    {
        string? path = ReadString(toolInput, "file_path") ?? ReadString(toolInput, "notebook_path");
        if (string.IsNullOrEmpty(path))
        {
            return HookDecision.Block(
                "LeakCheck blocked this edit (rule: hook input). The hook input names no file. Stop and tell the owner.");
        }

        string fullPath = Path.GetFullPath(path, _repoRoot);
        string? repoPath = ToRepoPath(fullPath);
        string shownPath = _matcher.HasHit(fullPath)
            ? "the target file (its path holds a flagged name)"
            : repoPath ?? fullPath;

        var report = new Report();
        foreach (string text in NewText(toolInput))
        {
            report.AddHits($"new text for {shownPath}", _matcher.FindHits(text));
        }

        if (report.HasFindings)
        {
            using var writer = new StringWriter();
            writer.WriteLine("LeakCheck blocked this edit (rule: leak check on file edits).");
            report.WriteTo(writer);
            writer.Write("Line and column count from the start of the new text. Remove the flagged name from it, then try again. "
                + "Never work around the check.");
            return HookDecision.Block(writer.ToString());
        }

        if (repoPath is null)
        {
            return HookDecision.Allow;
        }

        string? guard = _guardPaths.FindMatch(repoPath);
        if (guard is null)
        {
            return HookDecision.Allow;
        }

        bool creating = toolName == "Write" && !File.Exists(fullPath);
        if ((creating && repoPath.StartsWith("/tests/", StringComparison.OrdinalIgnoreCase)) || _guardEdits.Allows(repoPath))
        {
            return HookDecision.Allow;
        }

        return HookDecision.Block(
            $"LeakCheck blocked this {(creating ? "new file" : "edit")} (rule: guard files). {shownPath} matches the guard path "
            + $"{guard} in .github/guard-paths.txt. Stop and ask the owner: changing it needs a session started with "
            + "CB_GUARD_EDITS allowing it.");
    }

    private string? ToRepoPath(string fullPath)
    {
        string relative = Path.GetRelativePath(_repoRoot, fullPath);
        bool outside = relative == "."
            || relative == ".."
            || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal)
            || Path.IsPathRooted(relative);
        return outside ? null : "/" + relative.Replace('\\', '/');
    }

    private static IEnumerable<string> NewText(JsonElement toolInput)
    {
        foreach (JsonProperty property in toolInput.EnumerateObject())
        {
            if (!NotNewText.Contains(property.Name))
            {
                foreach (string text in Strings(property.Value))
                {
                    yield return text;
                }
            }
        }
    }

    private static IEnumerable<string> Strings(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            yield return element.GetString() ?? string.Empty;
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (string text in element.EnumerateArray().SelectMany(Strings))
            {
                yield return text;
            }
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (string text in element.EnumerateObject().SelectMany(property => Strings(property.Value)))
            {
                yield return text;
            }
        }
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
