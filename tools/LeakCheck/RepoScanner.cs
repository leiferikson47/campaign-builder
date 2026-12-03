using System.Text;

namespace CampaignBuilder.LeakCheck;

/// <summary>
/// Scans what git is about to record (staged files), what it holds (files at HEAD), what a set
/// of commits adds (messages and changed files) or a commit message file, plus the never-commit
/// check. Each file's path and text are scanned; binary files and files over 5 MB are skipped with
/// a note. Commit messages are also checked against the authorship rule.
/// </summary>
public sealed class RepoScanner
{
    public const int BinaryProbeBytes = 8 * 1024;
    public const int MaxFileBytes = 5 * 1024 * 1024;

    /// <summary>The scissors line git commit -v puts above the diff, after its comment character.</summary>
    private const string ScissorsTail = " ------------------------ >8 ------------------------";

    private readonly string _repoRoot;
    private readonly Git _git;
    private readonly Matcher _matcher;

    public RepoScanner(string repoRoot, Git git, Matcher matcher)
    {
        _repoRoot = repoRoot;
        _git = git;
        _matcher = matcher;
    }

    /// <summary>Scans the staged files (their content in the index) and runs the never-commit check.</summary>
    public void ScanStaged(Report report)
    {
        IReadOnlyList<string> paths = _git.RunForPaths(
            "diff", "--cached", "--name-only", "-z", "--no-renames", "--diff-filter=ACMRT");
        ScanFiles("staged", paths, _git.ReadObjects(paths.Select(path => ":0:" + path).ToList()), report);
        CheckNeverCommit(report);
    }

    /// <summary>Scans every file at HEAD and runs the never-commit check.</summary>
    public void ScanTree(Report report)
    {
        IReadOnlyList<string> paths = _git.RunForPaths("ls-tree", "-r", "-z", "--name-only", "HEAD");
        ScanFiles("HEAD", paths, _git.ReadObjects(paths.Select(path => "HEAD:" + path).ToList()), report);
        CheckNeverCommit(report);
    }

    /// <summary>
    /// Scans each commit in base..head: its message, and the files it adds or changes
    /// (a merge is compared with its first parent).
    /// </summary>
    public void ScanRange(string baseRef, string headRef, Report report) =>
        ScanCommits(_git.RunForText("rev-list", "--reverse", $"{baseRef}..{headRef}", "--"), report);

    /// <summary>Scans every commit reachable from head, the root commit included (a root commit's whole tree is scanned).</summary>
    public void ScanHistory(string headRef, Report report) =>
        ScanCommits(_git.RunForText("rev-list", "--reverse", headRef, "--"), report);

    /// <summary>
    /// Scans a commit message: names and the authorship rule. Everything from the scissors line on
    /// (the diff that git commit -v adds) is left out.
    /// </summary>
    public void ScanMessage(string location, string text, Report report)
    {
        string message = CutAtScissors(text);
        report.AddHits(location, _matcher.FindHits(message));
        report.AddAuthorshipFindings(location, Authorship.FindLines(message));
    }

    /// <summary>Scans the working-tree files that "git add -A" would stage: modified and untracked, not ignored.</summary>
    public void ScanWorkingTreeChanges(Report report)
    {
        List<string> paths = _git.RunForPaths("ls-files", "-z", "--modified", "--others", "--exclude-standard")
            .Distinct(StringComparer.Ordinal)
            .ToList();
        ScanFiles("working-tree", paths, paths.Select(ReadWorkingFile).ToList(), report);
    }

    /// <summary>Reports every tracked or staged file that matches a .gitignore rule.</summary>
    public void CheckNeverCommit(Report report)
    {
        IReadOnlyList<string> paths = _git.RunForPaths("ls-files", "-z", "--cached", "--ignored", "--exclude-standard");
        for (int i = 0; i < paths.Count; i++)
        {
            string shown = _matcher.HasHit(paths[i]) ? $"ignored file #{i + 1}" : paths[i];
            report.AddFinding(
                $"never-commit: {shown} is tracked or staged but matches a .gitignore rule (remove it with git rm --cached)");
        }
    }

    private void ScanCommits(string revList, Report report)
    {
        string[] commits = revList.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string commit in commits)
        {
            string label = "commit " + commit[..7];
            string message = ReadCommitMessage(commit);
            report.AddHits(label + " message", _matcher.FindHits(message));
            report.AddAuthorshipFindings(label + " message", Authorship.FindLines(message));
            string[] parents = _git.RunForText("rev-list", "--parents", "-n", "1", commit)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            IReadOnlyList<string> paths = parents.Length > 1
                ? _git.RunForPaths("diff-tree", "-r", "-z", "--name-only", "--no-renames", "--diff-filter=ACMRT", parents[1], commit)
                : _git.RunForPaths("ls-tree", "-r", "-z", "--name-only", commit);
            ScanFiles(label, paths, _git.ReadObjects(paths.Select(path => $"{commit}:{path}").ToList()), report);
        }
    }

    private string ReadCommitMessage(string commit)
    {
        string raw = _git.RunForText("cat-file", "commit", commit);
        int blankLine = raw.IndexOf("\n\n", StringComparison.Ordinal);
        return blankLine < 0 ? string.Empty : raw[(blankLine + 2)..];
    }

    /// <summary>
    /// Reads a working-tree file, or says why it has nothing to scan. Git lists an embedded
    /// repository as "dir/", and lists a symbolic link as itself.
    /// </summary>
    private GitObject ReadWorkingFile(string relativePath)
    {
        string fullPath = Path.Combine(_repoRoot, relativePath).TrimEnd('/', '\\');
        if (new FileInfo(fullPath).LinkTarget is not null && !File.Exists(fullPath))
        {
            return new GitObject(null, Missing: false, "not a regular file: a symbolic link that doesn't point to a file");
        }

        if (Directory.Exists(fullPath))
        {
            return new GitObject(null, Missing: false, "not a regular file: a directory, such as an embedded Git repository");
        }

        if (!File.Exists(fullPath))
        {
            return new GitObject(null, Missing: false, "missing (deleted after it was listed)");
        }

        return new GitObject(File.ReadAllBytes(fullPath), Missing: false);
    }

    /// <summary>Throws LeakCheckException if git couldn't find one of the files.</summary>
    private void ScanFiles(string listName, IReadOnlyList<string> paths, IReadOnlyList<GitObject> contents, Report report)
    {
        for (int i = 0; i < paths.Count; i++)
        {
            if (contents[i].Missing)
            {
                // Named by number only: the path itself could hold a name.
                throw new LeakCheckException(
                    $"git could not read {listName} file #{i + 1}, so it can't be scanned. Look for an unusual file name or a submodule in that list.");
            }

            IReadOnlyList<Hit> pathHits = _matcher.FindHits(paths[i]);
            report.AddHits($"path of {listName} file #{i + 1}", pathHits);
            string shown = pathHits.Count > 0
                ? $"{listName} file #{i + 1}"
                : (listName.StartsWith("commit ", StringComparison.Ordinal) ? $"{listName} {paths[i]}" : paths[i]);
            byte[]? content = contents[i].Content;
            if (content is null)
            {
                if (contents[i].SkipReason is string reason)
                {
                    report.AddNote($"skipped ({reason}): {shown}");
                }

                continue; // deleted, or not a regular file (a submodule whose commit is in this repo)
            }

            if (content.Length > MaxFileBytes)
            {
                report.AddNote($"skipped (over 5 MB): {shown}");
            }
            else if (IsBinary(content))
            {
                report.AddNote($"skipped (binary): {shown}");
            }
            else
            {
                report.AddHits(shown, _matcher.FindHits(Encoding.UTF8.GetString(content)));
            }
        }
    }

    private static string CutAtScissors(string text)
    {
        int start = 0;
        while (start < text.Length)
        {
            int end = text.IndexOf('\n', start);
            string line = (end < 0 ? text[start..] : text[start..end]).TrimEnd('\r');
            if (line.Length == ScissorsTail.Length + 1 && line.EndsWith(ScissorsTail, StringComparison.Ordinal))
            {
                return text[..start];
            }

            if (end < 0)
            {
                break;
            }

            start = end + 1;
        }

        return text;
    }

    private static bool IsBinary(byte[] content) =>
        content.AsSpan(0, Math.Min(content.Length, BinaryProbeBytes)).Contains((byte)0);
}
