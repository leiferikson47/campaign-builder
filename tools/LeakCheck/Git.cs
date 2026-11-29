using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace CampaignBuilder.LeakCheck;

/// <summary>
/// Runs git in one folder. Arguments go to git as a list, never through a shell. Git's error
/// output is read but never printed, because it can quote file names.
/// </summary>
public sealed class Git
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private readonly string _workingDirectory;

    public Git(string workingDirectory)
    {
        _workingDirectory = workingDirectory;
    }

    /// <summary>Runs git and returns its output as text. Throws LeakCheckException if git fails.</summary>
    public string RunForText(params string[] arguments)
    {
        (int exitCode, byte[] output) = Run(arguments);
        if (exitCode != 0)
        {
            throw new LeakCheckException($"git {arguments[0]} failed with exit code {exitCode}.");
        }

        return Utf8.GetString(output);
    }

    /// <summary>Runs git and returns its output as text, or null if git fails.</summary>
    public string? TryRunForText(params string[] arguments)
    {
        (int exitCode, byte[] output) = Run(arguments);
        return exitCode == 0 ? Utf8.GetString(output) : null;
    }

    /// <summary>Runs a git command that prints NUL-separated paths (-z) and returns them.</summary>
    public IReadOnlyList<string> RunForPaths(params string[] arguments) =>
        RunForText(arguments).Split('\0', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Reads objects such as "HEAD:path" or ":0:path" with one git cat-file --batch call.
    /// Returns each blob's bytes; no content for an object that isn't a blob; and Missing for a
    /// name git couldn't find.
    /// </summary>
    public IReadOnlyList<GitObject> ReadObjects(IReadOnlyList<string> objectNames)
    {
        if (objectNames.Count == 0)
        {
            return [];
        }

        if (objectNames.Any(name => name.Contains('\n') || name.Contains('\r')))
        {
            throw new LeakCheckException("a file path holds a line break, which the leak check can't read.");
        }

        using Process process = Start(["cat-file", "--batch"]);
        Task<string> errors = process.StandardError.ReadToEndAsync();
        Task writer = Task.Run(() =>
        {
            foreach (string name in objectNames)
            {
                process.StandardInput.Write(name);
                process.StandardInput.Write('\n');
            }

            process.StandardInput.Close();
        });

        using var output = new BufferedStream(process.StandardOutput.BaseStream);
        var blobs = new List<GitObject>(objectNames.Count);
        for (int i = 0; i < objectNames.Count; i++)
        {
            string[] parts = ReadHeaderLine(output).Split(' ');
            if (parts.Length == 3
                && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out long size))
            {
                var content = new byte[size];
                output.ReadExactly(content);
                output.ReadByte(); // the newline after each object
                blobs.Add(new GitObject(parts[1] == "blob" ? content : null, Missing: false));
            }
            else
            {
                blobs.Add(new GitObject(null, Missing: true)); // "<name> missing" or "<name> ambiguous"
            }
        }

        writer.Wait();
        process.WaitForExit();
        errors.Wait();
        return blobs;
    }

    private (int ExitCode, byte[] Output) Run(string[] arguments)
    {
        using Process process = Start(arguments);
        process.StandardInput.Close();
        Task<string> errors = process.StandardError.ReadToEndAsync();
        using var output = new MemoryStream();
        process.StandardOutput.BaseStream.CopyTo(output);
        process.WaitForExit();
        errors.Wait();
        return (process.ExitCode, output.ToArray());
    }

    private Process Start(IEnumerable<string> arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = _workingDirectory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            return Process.Start(startInfo) ?? throw new LeakCheckException("git could not be started.");
        }
        catch (Win32Exception)
        {
            throw new LeakCheckException($"git could not be started in {_workingDirectory} (is git on PATH?).");
        }
    }

    private static string ReadHeaderLine(Stream stream)
    {
        var bytes = new List<byte>();
        while (true)
        {
            int next = stream.ReadByte();
            if (next < 0)
            {
                throw new LeakCheckException("git cat-file stopped before returning every file.");
            }

            if (next == '\n')
            {
                return Utf8.GetString(bytes.ToArray());
            }

            bytes.Add((byte)next);
        }
    }
}
