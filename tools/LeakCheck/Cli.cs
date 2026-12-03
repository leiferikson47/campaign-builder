using System.Text.Json;

namespace CampaignBuilder.LeakCheck;

/// <summary>
/// The command line: runs one command and returns its exit code (0 clean or allowed,
/// 1 findings, 2 tool error or hook block). Everything it reads comes in as parameters,
/// so tests can run it in-process.
/// </summary>
public static class Cli
{
    public const int Clean = 0;
    public const int Findings = 1;
    public const int ErrorOrBlock = 2;

    private const string Usage =
        "usage: LeakCheck [--repo <dir>] <command>\n"
        + "  scan staged | scan tree | scan range <base> <head> | scan range --all <head> | scan message <file>\n"
        + "  canary\n"
        + "  build-hashes --names <file> --allow <file> --out <file>\n"
        + "  check-codeowners\n"
        + "  hook shell | hook edit   (Claude Code hook input on stdin)";

    /// <summary>The made-up canary name, built at run time so its two words never sit together in the source.</summary>
    public static string CanaryName() => CanaryFirstWord() + " " + CanarySecondWord();

    /// <summary>
    /// The canary's three forms, built at run time: 1 the two words with a space, 2 the two
    /// capitalized words with none, 3 the two lowercase words with none (only a joined hash catches 3).
    /// </summary>
    public static IReadOnlyList<string> CanaryForms() =>
    [
        CanaryName(),
        CanaryFirstWord() + CanarySecondWord(),
        (CanaryFirstWord() + CanarySecondWord()).ToLowerInvariant(),
    ];

    private static string CanaryFirstWord() => string.Concat("Quill", "ith");

    private static string CanarySecondWord() => string.Concat("Varn", "moor");

    public static int Run(
        IReadOnlyList<string> args, TextReader stdin, TextWriter stdout, TextWriter stderr,
        string? guardEditsSetting, string homeDirectory)
    {
        try
        {
            return Dispatch(args, stdin, stdout, stderr, guardEditsSetting, homeDirectory);
        }
        catch (LeakCheckException ex)
        {
            stderr.WriteLine($"LeakCheck error: {ex.Message} Nothing was checked, so this counts as a failure; tell the owner.");
            return ErrorOrBlock;
        }
        catch (Exception ex)
        {
            // An unexpected exception's message could quote scanned text, so only its type is shown.
            stderr.WriteLine(
                $"LeakCheck error: unexpected {ex.GetType().Name}. Nothing was checked, so this counts as a failure; tell the owner.");
            return ErrorOrBlock;
        }
    }

    private static int Dispatch(
        IReadOnlyList<string> args, TextReader stdin, TextWriter stdout, TextWriter stderr,
        string? guardEditsSetting, string homeDirectory)
    {
        string? repoOption = null;
        string[] command = args.ToArray();
        if (command is ["--repo", string repo, .. string[] rest])
        {
            repoOption = repo;
            command = rest;
        }

        return command switch
        {
            ["scan", "staged"] => Scan(Repo(repoOption), stdout, (scanner, report) => scanner.ScanStaged(report)),
            ["scan", "tree"] => Scan(Repo(repoOption), stdout, (scanner, report) => scanner.ScanTree(report)),
            ["scan", "range", "--all", string historyHead] =>
                Scan(Repo(repoOption), stdout, (scanner, report) => scanner.ScanHistory(historyHead, report)),
            ["scan", "range", string baseRef, string headRef] =>
                Scan(Repo(repoOption), stdout, (scanner, report) => scanner.ScanRange(baseRef, headRef, report)),
            ["scan", "message", string messagePath] => ScanMessage(Repo(repoOption), messagePath, stdout),
            ["canary"] => Canary(Repo(repoOption), stdout),
            ["build-hashes", .. string[] options] => BuildHashes(options, stdout),
            ["check-codeowners"] => CheckCodeOwners(Repo(repoOption), stdout),
            ["hook", "shell" or "edit"] => Hook(command[1], Repo(repoOption), stdin, stderr, guardEditsSetting, homeDirectory),
            _ => throw new LeakCheckException("unknown command.\n" + Usage),
        };
    }

    private static string Repo(string? repoOption) =>
        Path.GetFullPath(repoOption ?? new Git(Directory.GetCurrentDirectory()).RunForText("rev-parse", "--show-toplevel").Trim());

    private static string HashFilePath(string repo) => Path.Combine(repo, "tools", "LeakCheck", "nonsrd-names.sha256");

    private static string AllowListPath(string repo) => Path.Combine(repo, "tools", "LeakCheck", "allow-list.txt");

    private static string GuardPathsPath(string repo) => Path.Combine(repo, ".github", "guard-paths.txt");

    private static string CodeOwnersPath(string repo) => Path.Combine(repo, ".github", "CODEOWNERS");

    private static Matcher LoadMatcher(string repo) =>
        new(HashFile.Load(HashFilePath(repo)), AllowList.Load(AllowListPath(repo)));

    private static int Scan(string repo, TextWriter stdout, Action<RepoScanner, Report> scan)
    {
        var report = new Report();
        scan(new RepoScanner(repo, new Git(repo), LoadMatcher(repo)), report);
        return Finish(report, stdout);
    }

    private static int ScanMessage(string repo, string messagePath, TextWriter stdout)
    {
        Matcher matcher = LoadMatcher(repo);
        string shown = matcher.HasHit(messagePath) ? "message file" : messagePath;
        string text;
        try
        {
            text = File.ReadAllText(messagePath);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new LeakCheckException($"the commit message file was not found: {shown}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new LeakCheckException($"the commit message file could not be read: {shown}");
        }

        var report = new Report();
        new RepoScanner(repo, new Git(repo), matcher).ScanMessage(shown, text, report);
        return Finish(report, stdout);
    }

    private static int Finish(Report report, TextWriter stdout)
    {
        report.WriteTo(stdout);
        if (!report.HasFindings)
        {
            return Clean;
        }

        stdout.WriteLine("Remove the flagged text at each position (open the file there; the text is never shown). Never work around the check.");
        if (report.HasAuthorshipFindings)
        {
            stdout.WriteLine(
                "A \"rule: authorship\" finding means a commit message holds an AI co-author trailer, a session link or a "
                + "generated-with line. The owner is the only author: remove that line.");
        }

        return Findings;
    }

    private static int Canary(string repo, TextWriter stdout)
    {
        Matcher matcher = LoadMatcher(repo);
        IReadOnlyList<string> forms = CanaryForms();
        List<int> missing = Enumerable.Range(1, forms.Count).Where(form => !matcher.HasHit(forms[form - 1])).ToList();
        if (missing.Count == 0)
        {
            stdout.WriteLine(
                $"canary found: the committed hash file catches all {forms.Count} forms of the made-up test name "
                + "(1 spaced, 2 joined and capitalized, 3 joined and lowercase).");
            return Clean;
        }

        stdout.WriteLine(
            $"canary NOT found: form(s) {string.Join(", ", missing)} of {forms.Count} (1 spaced, 2 joined and capitalized, "
            + "3 joined and lowercase) aren't caught by the committed hash file, so the leak check may be checking nothing.");
        return Findings;
    }

    private static int BuildHashes(string[] options, TextWriter stdout)
    {
        string namesPath = Option(options, "--names");
        string allowPath = Option(options, "--allow");
        string outPath = Option(options, "--out");
        HashBuildResult result = HashBuilder.Build(ListFile.ReadLines(namesPath, "names file"), AllowList.Load(allowPath));
        if (result.SortedHashes.Count == 0)
        {
            throw new LeakCheckException("no names were left to hash, so no hash file was written.");
        }

        HashFile.Write(outPath, result.SortedHashes, result.MaxWords, result.SortedJoinedHashes);
        stdout.WriteLine($"lines read: {result.LinesRead}");
        stdout.WriteLine($"blank or comment lines dropped: {result.BlankOrCommentDropped}");
        stdout.WriteLine($"allow-listed names dropped: {result.AllowListedDropped}");
        stdout.WriteLine($"duplicates dropped: {result.DuplicatesDropped}");
        stdout.WriteLine($"hashes written: {result.SortedHashes.Count}");
        stdout.WriteLine($"joined forms written: {result.SortedJoinedHashes.Count}");
        stdout.WriteLine($"max-words: {result.MaxWords}");
        return Clean;
    }

    private static string Option(string[] options, string name)
    {
        int index = Array.IndexOf(options, name);
        if (index < 0 || index + 1 >= options.Length)
        {
            throw new LeakCheckException($"build-hashes needs {name} <file>.\n{Usage}");
        }

        return options[index + 1];
    }

    private static int CheckCodeOwners(string repo, TextWriter stdout)
    {
        GuardPaths guardPaths = GuardPaths.Load(GuardPathsPath(repo));
        if (guardPaths.Entries.Count == 0)
        {
            throw new LeakCheckException("the guard-path list is empty, so there is nothing to check.");
        }

        string[] codeOwners = ListFile.ReadLines(CodeOwnersPath(repo), "CODEOWNERS file");
        IReadOnlyList<string> tracked = new Git(repo).RunForPaths("ls-files", "-z");
        IReadOnlyList<string> problems = CodeOwnersCheck.FindProblems(guardPaths, codeOwners, tracked);
        foreach (string problem in problems)
        {
            stdout.WriteLine($"check-codeowners: {problem}");
        }

        stdout.WriteLine(problems.Count == 0
            ? $"check-codeowners: all {guardPaths.Entries.Count} guard paths have an owner and match tracked files."
            : $"{problems.Count} problem(s)");
        return problems.Count == 0 ? Clean : Findings;
    }

    private static int Hook(
        string kind, string repo, TextReader stdin, TextWriter stderr, string? guardEditsSetting, string homeDirectory)
    {
        JsonElement root;
        try
        {
            using JsonDocument document = JsonDocument.Parse(stdin.ReadToEnd());
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new LeakCheckException("the hook input is not valid JSON.");
        }

        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("tool_input", out JsonElement toolInput)
            || toolInput.ValueKind != JsonValueKind.Object)
        {
            throw new LeakCheckException("the hook input has no tool_input object.");
        }

        string toolName = root.TryGetProperty("tool_name", out JsonElement name) && name.ValueKind == JsonValueKind.String
            ? name.GetString() ?? string.Empty
            : string.Empty;
        HookDecision decision = kind == "shell"
            ? new ShellHook(repo, new Git(repo), new Lazy<Matcher>(() => LoadMatcher(repo)), homeDirectory).Evaluate(toolInput)
            : new EditHook(repo, LoadMatcher(repo), GuardPaths.Load(GuardPathsPath(repo)), GuardEdits.Parse(guardEditsSetting))
                .Evaluate(toolName, toolInput);
        if (decision.Allowed)
        {
            return Clean;
        }

        stderr.WriteLine(decision.Reason);
        return ErrorOrBlock;
    }
}
