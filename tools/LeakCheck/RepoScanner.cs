using System.Text;

namespace CampaignBuilder.LeakCheck;

/// <summary>
/// Scans what git is about to record (staged files), what it holds (files at HEAD) or what a set
/// of commits adds (messages and changed files), plus the never-commit check. Each file's path
/// and text are scanned; binary files and files over 5 MB are skipped with a note.
/// </summary>
public sealed class RepoScanner
{
    public const int BinaryProbeBytes = 8 * 1024;
    public const int MaxFileBytes = 5 * 1024 * 1024;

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
    public void ScanRange(string baseRef, string headRef, Report report)
    {
        string[] commits = _git.RunForText("rev-list", "--reverse", $"{baseRef}..{headRef}", "--")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string commit in commits)
        {
            string label = "commit " + commit[..7];
            report.AddHits(label + " message", _matcher.FindHits(ReadCommitMessage(commit)));
            string[] parents = _git.RunForText("rev-list", "--parents", "-n", "1", commit)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            IReadOnlyList<string> paths = parents.Length > 1
                ? _git.RunForPaths("diff-tree", "-r", "-z", "--name-only", "--no-renames", "--diff-filter=ACMRT", parents[1], commit)
                : _git.RunForPaths("ls-tree", "-r", "-z", "--name-only", commit);
            ScanFiles(label, paths, _git.ReadObjects(paths.Select(path => $"{commit}:{path}").ToList()), report);
        }
    }

    /// <summary>Scans the working-tree files that "git add -A" would stage: modified and untracked, not ignored.</summary>
    public void ScanWorkingTreeChanges(Report report)
    {
        List<string> paths = _git.RunForPaths("ls-files", "-z", "--modified", "--others", "--exclude-standard")
            .Distinct(StringComparer.Ordinal)
            .ToList();
        ScanFiles("working-tree", paths, paths.Select(path => new GitObject(ReadWorkingFile(path), Missing: false)).ToList(), report);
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

    private string ReadCommitMessage(string commit)
    {
        string raw = _git.RunForText("cat-file", "commit", commit);
        int blankLine = raw.IndexOf("\n\n", StringComparison.Ordinal);
        return blankLine < 0 ? string.Empty : raw[(blankLine + 2)..];
    }

    private byte[]? ReadWorkingFile(string relativePath)
    {
        string fullPath = Path.Combine(_repoRoot, relativePath);
        return File.Exists(fullPath) ? File.ReadAllBytes(fullPath) : null;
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

    private static bool IsBinary(byte[] content) =>
        content.AsSpan(0, Math.Min(content.Length, BinaryProbeBytes)).Contains((byte)0);
}
