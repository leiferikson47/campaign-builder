using System.Text.Json;
using System.Text.RegularExpressions;

namespace CampaignBuilder.LeakCheck;

/// <summary>
/// The Claude Code hook for shell commands (Bash and Monitor). It blocks a git commit or git push
/// whose content has a hit, gh pr and gh issue commands whose text has a hit, a git commit, gh pr or
/// gh issue command whose text breaks the authorship rule, and any command that names the private
/// data folder together with a copy or a write. Other commands are allowed without running git.
/// It reads the command as text; it is not a shell parser.
/// </summary>
public sealed partial class ShellHook
{
    private const string FixLeaks =
        "Remove the flagged text at each position (open the file there; this message never shows the text), then try again. "
        + "\"staged file #k\" means the k-th line of git diff --cached --name-only. Never work around the check.";

    private const string AuthorshipHelp =
        " A \"rule: authorship\" finding means the text holds an AI co-author trailer, a session link or a "
        + "generated-with line. The owner is the only author: remove that line.";

    private static readonly string[] CopyCommands = ["cp", "mv", "rsync", "ln", "ditto", "install", "tee"];

    private readonly string _repoRoot;
    private readonly Git _git;
    private readonly Lazy<Matcher> _matcher;
    private readonly string[] _dataFolderSpellings;

    public ShellHook(string repoRoot, Git git, Lazy<Matcher> matcher, string homeDirectory)
    {
        _repoRoot = repoRoot;
        _git = git;
        _matcher = matcher;
        _dataFolderSpellings =
        [
            "~/Projects/campaign-builder-data",
            "$HOME/Projects/campaign-builder-data",
            "${HOME}/Projects/campaign-builder-data",
            "\"$HOME\"/Projects/campaign-builder-data",
            "\"${HOME}\"/Projects/campaign-builder-data",
            Path.Combine(homeDirectory, "Projects", "campaign-builder-data").Replace('\\', '/'),
        ];
    }

    public HookDecision Evaluate(JsonElement toolInput)
    {
        if (!toolInput.TryGetProperty("command", out JsonElement commandElement)
            || commandElement.ValueKind != JsonValueKind.String)
        {
            // A Monitor call can watch a WebSocket ("ws" or "url") instead of running a command.
            return toolInput.TryGetProperty("ws", out _) || toolInput.TryGetProperty("url", out _)
                ? HookDecision.Allow
                : HookDecision.Block(
                    "LeakCheck blocked this command (rule: hook input). The hook input holds no command to check. Stop and tell the owner.");
        }

        string command = commandElement.GetString() ?? string.Empty;
        if (NamesDataFolder(command) && CopiesOrWrites(command))
        {
            return HookDecision.Block(
                "LeakCheck blocked this command (rule: no copies from the private data folder). It names the private data "
                + "folder together with a copy or a write. Nothing from that folder may be copied into the repo. Stop and ask the owner.");
        }

        bool commits = false;
        bool commitsAll = false;
        bool adds = false;
        bool pushes = false;
        bool ghPrOrIssue = false;
        foreach (string[] tokens in SplitSegments(command))
        {
            int git = Array.FindIndex(tokens, token => ProgramName(token) == "git");
            if (git >= 0)
            {
                string[] rest = tokens[(git + 1)..];
                if (rest.Contains("commit"))
                {
                    commits = true;
                    commitsAll |= rest.Any(IsAllFlag);
                }

                adds |= rest.Contains("add");
                pushes |= rest.Contains("push");
            }

            int gh = Array.FindIndex(tokens, token => ProgramName(token) == "gh");
            ghPrOrIssue |= gh >= 0 && tokens[(gh + 1)..].Any(token => token is "pr" or "issue");
        }

        if (ghPrOrIssue)
        {
            var report = new Report();
            report.AddHits("command text", _matcher.Value.FindHits(command));
            report.AddAuthorshipFindings("command text", Authorship.FindLines(command, lineStartAfterQuote: true));
            if (report.HasFindings)
            {
                return Blocked("gh command", "leak check on gh pr and gh issue text", report,
                    "Remove the flagged text from the command, then try again."
                    + (report.HasAuthorshipFindings ? AuthorshipHelp : string.Empty)
                    + " Never work around the check.");
            }
        }

        if (commits)
        {
            var report = new Report();
            report.AddHits("command text", _matcher.Value.FindHits(command));
            report.AddAuthorshipFindings("command text", Authorship.FindLines(command, lineStartAfterQuote: true));
            var scanner = new RepoScanner(_repoRoot, _git, _matcher.Value);
            scanner.ScanStaged(report);
            if (adds || commitsAll)
            {
                // The hook runs before the command, so files it would stage aren't staged yet.
                scanner.ScanWorkingTreeChanges(report);
            }

            if (report.HasFindings)
            {
                return Blocked("git commit", "leak check before commit", report,
                    FixLeaks + (report.HasAuthorshipFindings ? AuthorshipHelp : string.Empty));
            }
        }

        if (pushes)
        {
            var report = new Report();
            string upstream = _git.TryRunForText("rev-parse", "--abbrev-ref", "--symbolic-full-name", "@{u}")?.Trim() ?? string.Empty;
            new RepoScanner(_repoRoot, _git, _matcher.Value)
                .ScanRange(upstream.Length > 0 ? upstream : "origin/main", "HEAD", report);
            if (report.HasFindings)
            {
                return Blocked("git push", "leak check before push", report,
                    "The commits being pushed hold flagged text. Stop and ask the owner how to fix those commits. Never work around the check."
                    + (report.HasAuthorshipFindings ? AuthorshipHelp : string.Empty));
            }
        }

        return HookDecision.Allow;
    }

    private bool NamesDataFolder(string command)
    {
        string normalized = command.Replace('\\', '/');
        return _dataFolderSpellings.Any(spelling => normalized.Contains(spelling, StringComparison.OrdinalIgnoreCase));
    }

    private static bool CopiesOrWrites(string command) =>
        command.Contains('>') || WordSeparator().Split(command).Any(token => CopyCommands.Contains(ProgramName(token)));

    private static IEnumerable<string[]> SplitSegments(string command) =>
        SegmentSeparator().Split(command)
            .Select(segment => WhiteSpace().Split(segment.Trim())
                .Select(token => token.Trim('"', '\''))
                .Where(token => token.Length > 0)
                .ToArray());

    private static string ProgramName(string token)
    {
        string name = token.Trim('"', '\'').TrimStart('(', '$', '`', '{');
        name = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    private static bool IsAllFlag(string token) =>
        token == "--all"
        || (token.Length > 1 && token[0] == '-' && token[1] != '-' && token.Skip(1).All(char.IsLetter) && token.Contains('a'));

    private static HookDecision Blocked(string action, string rule, Report report, string nextStep)
    {
        using var writer = new StringWriter();
        writer.WriteLine($"LeakCheck blocked this {action} (rule: {rule}).");
        report.WriteTo(writer);
        writer.Write(nextStep);
        return HookDecision.Block(writer.ToString());
    }

    [GeneratedRegex(@"&&|\|\||[;|&\n]")]
    private static partial Regex SegmentSeparator();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();

    [GeneratedRegex(@"[\s;|&()<>`]+")]
    private static partial Regex WordSeparator();
}
