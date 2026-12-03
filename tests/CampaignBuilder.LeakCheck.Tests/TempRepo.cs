using System.Diagnostics;
using System.Text;

namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>
/// A throwaway folder under the system temp folder, optionally a git repo, with the files the
/// tool reads. Deleted on Dispose.
/// </summary>
internal sealed class TempRepo : IDisposable
{
    public TempRepo(bool initGit = true)
    {
        Root = Path.Combine(Path.GetTempPath(), "leakcheck-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        if (initGit)
        {
            Git("init", "-q", "-b", "main");
            Git("config", "user.name", "Test");
            Git("config", "user.email", "test@example.invalid");
            Git("config", "commit.gpgsign", "false");
            Git("config", "core.autocrlf", "false");
        }
    }

    public string Root { get; }

    public string PathOf(string relativePath) =>
        Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Writes a hash file built from these names, and an allow-list (empty unless given).</summary>
    public void WriteHashFile(IEnumerable<string> names, IEnumerable<string>? allowed = null)
    {
        HashBuildResult built = HashBuilder.Build(names, new AllowList([]));
        Directory.CreateDirectory(PathOf("tools/LeakCheck"));
        HashFile.Write(PathOf("tools/LeakCheck/nonsrd-names.sha256"), built.SortedHashes, built.MaxWords, built.SortedJoinedHashes);
        WriteFile("tools/LeakCheck/allow-list.txt", string.Join('\n', allowed ?? []) + "\n");
    }

    public void WriteFile(string relativePath, string content) =>
        WriteBytes(relativePath, Encoding.UTF8.GetBytes(content));

    public void WriteBytes(string relativePath, byte[] content)
    {
        string path = PathOf(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    public string Git(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = Root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(startInfo)!;
        Task<string> errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {errors.Result}");
        }

        return output;
    }

    public void CommitAll(string message)
    {
        Git("add", "-A");
        Git("commit", "-q", "-m", message);
    }

    public void Dispose()
    {
        try
        {
            // Git marks its object files read-only, which blocks deleting them on Windows.
            foreach (string file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
