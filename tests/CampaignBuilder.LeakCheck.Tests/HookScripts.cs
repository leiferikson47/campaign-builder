using System.Diagnostics;

namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>What one process run returned: its exit code, and its standard output and error together.</summary>
internal sealed record ProcessResult(int ExitCode, string Output);

/// <summary>
/// Runs the real .githooks scripts against a temp repo. A stand-in "dotnet" script, first on PATH,
/// checks the arguments a hook passes and then runs the already-built LeakCheck.dll, so no test builds
/// the project. Create it after the repo's setup commits: from then on the repo uses the real hooks.
/// </summary>
internal sealed class HookScripts : IDisposable
{
    private const string StandInScript =
        "#!/bin/sh\n"
        + "# Test stand-in for dotnet: checks the arguments a hook passes, then runs the built LeakCheck.dll.\n"
        + "if [ \"$1\" != \"run\" ] || [ \"$2\" != \"--project\" ] || [ \"$3\" != \"$STANDIN_EXPECTED_PROJECT\" ] || [ \"$4\" != \"--\" ]; then\n"
        + "  echo \"dotnet stand-in: unexpected arguments: $*\" >&2\n"
        + "  exit 99\n"
        + "fi\n"
        + "shift 4\n"
        + "exec \"$STANDIN_REAL_DOTNET\" \"$STANDIN_LEAKCHECK_DLL\" \"$@\"\n";

    private readonly TempRepo _repo;
    private readonly string _standInFolder;
    private readonly string _emptyFolder;
    private readonly string _hooksFolder;
    private readonly string _realDotnet;
    private readonly string _expectedProject;

    public HookScripts(TempRepo repo)
    {
        _repo = repo;
        _realDotnet = FindOnPath("dotnet") ?? throw new InvalidOperationException("dotnet was not found on PATH.");
        _hooksFolder = Path.Combine(FindRepoRoot(), ".githooks");
        _expectedProject = repo.Git("rev-parse", "--show-toplevel").Trim() + "/tools/LeakCheck/LeakCheck.csproj";
        _standInFolder = Path.Combine(Path.GetTempPath(), "leakcheck-standin-" + Guid.NewGuid().ToString("N"));
        _emptyFolder = Path.Combine(Path.GetTempPath(), "leakcheck-empty-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_standInFolder);
        Directory.CreateDirectory(_emptyFolder);
        string standIn = Path.Combine(_standInFolder, "dotnet");
        File.WriteAllText(standIn, StandInScript);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(standIn, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        repo.Git("config", "core.hooksPath", _hooksFolder);
    }

    /// <summary>Runs git in the repo, with the stand-in dotnet first on PATH, so the real hooks run.</summary>
    public ProcessResult Git(params string[] arguments) => Run("git", arguments, WithStandIn(), stdin: null);

    /// <summary>Runs one hook script directly with sh and a PATH that holds no dotnet.</summary>
    public ProcessResult RunWithoutDotnet(string hook, string[] arguments, string? stdin = null)
    {
        var environment = new Dictionary<string, string> { ["PATH"] = _emptyFolder };
        return Run("/bin/sh", [Path.Combine(_hooksFolder, hook), .. arguments], environment, stdin);
    }

    public void Dispose()
    {
        foreach (string folder in new[] { _standInFolder, _emptyFolder })
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private Dictionary<string, string> WithStandIn() => new()
    {
        ["PATH"] = _standInFolder + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
        ["STANDIN_EXPECTED_PROJECT"] = _expectedProject,
        ["STANDIN_REAL_DOTNET"] = _realDotnet,
        ["STANDIN_LEAKCHECK_DLL"] = Path.Combine(AppContext.BaseDirectory, "LeakCheck.dll"),
    };

    private ProcessResult Run(string fileName, IEnumerable<string> arguments, Dictionary<string, string> environment, string? stdin)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = _repo.Root,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach ((string key, string value) in environment)
        {
            startInfo.Environment[key] = value;
        }

        using Process process = Process.Start(startInfo)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> errors = process.StandardError.ReadToEndAsync();
        try
        {
            if (stdin is not null)
            {
                process.StandardInput.Write(stdin);
            }

            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // A script may legitimately end before reading its input (pre-push stops at once when dotnet is
            // missing), and writing to it then fails with a broken pipe. That is ignored only if the script
            // has exited; the short wait lets the exit be noticed. A script still running is rethrown.
            if (!process.WaitForExit(TimeSpan.FromSeconds(10)))
            {
                throw;
            }
        }

        process.WaitForExit();
        return new ProcessResult(process.ExitCode, output.Result + errors.Result);
    }

    private static string? FindOnPath(string name) =>
        (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder, name))
            .FirstOrDefault(File.Exists);

    // Walks up from the test's output folder to the folder holding global.json (the repo root).
    private static string FindRepoRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "global.json")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException($"No global.json found above '{AppContext.BaseDirectory}'; cannot locate the repo root.");
    }
}
