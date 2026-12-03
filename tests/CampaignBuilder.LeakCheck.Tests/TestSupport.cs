using System.Text.Json.Nodes;

namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>Made-up names the tests plant. None comes from a book.</summary>
internal static class Names
{
    public const string OneWord = "Brannoch";
    public const string TwoWords = "Ossivane Thrum";
    public static readonly string[] All = [OneWord, TwoWords];
}

/// <summary>What one in-process run of the tool returned.</summary>
internal sealed record CliResult(int ExitCode, string Stdout, string Stderr);

/// <summary>Runs the tool in-process against a test folder.</summary>
internal static class LeakCheckRunner
{
    public const string Home = "/home/tester";

    public static CliResult Run(string repo, string[] args, string stdin = "", string? guardEdits = null)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int exitCode = Cli.Run(["--repo", repo, .. args], new StringReader(stdin), stdout, stderr, guardEdits, Home);
        return new CliResult(exitCode, stdout.ToString(), stderr.ToString());
    }
}

/// <summary>Checks that no output ever holds a planted name.</summary>
internal static class OutputAssert
{
    public static void HoldsNoPlantedName(CliResult result)
    {
        foreach (string word in new[] { "brannoch", "ossivane", "thrum" })
        {
            Assert.DoesNotContain(word, result.Stdout, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(word, result.Stderr, StringComparison.OrdinalIgnoreCase);
        }
    }
}

/// <summary>Builds the JSON that Claude Code sends a PreToolUse hook on stdin.</summary>
internal static class HookInput
{
    public static string Bash(string command) =>
        Json("Bash", new JsonObject { ["command"] = command });

    public static string Monitor(JsonObject toolInput) => Json("Monitor", toolInput);

    /// <summary>A Monitor call that runs a command, with the fields of the Monitor tool schema (Claude Code 2.1.334).</summary>
    public static string MonitorCommand(string command) =>
        Json("Monitor", new JsonObject { ["command"] = command, ["description"] = "test watch", ["timeout_ms"] = 300000 });

    /// <summary>A Monitor call that watches a WebSocket, with the fields of the Monitor tool schema (Claude Code 2.1.334).</summary>
    public static string MonitorWebSocket(string url) =>
        Json("Monitor", new JsonObject
        {
            ["ws"] = new JsonObject { ["url"] = url, ["protocols"] = new JsonArray("v1") },
            ["description"] = "test socket",
            ["timeout_ms"] = 300000,
        });

    /// <summary>A NotebookEdit call, with the fields of the NotebookEdit tool schema (Claude Code 2.1.334).</summary>
    public static string NotebookEdit(string notebookPath, string newSource) =>
        Json("NotebookEdit", new JsonObject
        {
            ["notebook_path"] = notebookPath,
            ["new_source"] = newSource,
            ["cell_id"] = "cell-1",
            ["cell_type"] = "markdown",
            ["edit_mode"] = "insert",
        });

    public static string Write(string filePath, string content) =>
        Json("Write", new JsonObject { ["file_path"] = filePath, ["content"] = content });

    public static string Edit(string filePath, string oldString, string newString) =>
        Json("Edit", new JsonObject
        {
            ["file_path"] = filePath,
            ["old_string"] = oldString,
            ["new_string"] = newString,
            ["replace_all"] = false,
        });

    private static string Json(string toolName, JsonObject toolInput) =>
        new JsonObject
        {
            ["hook_event_name"] = "PreToolUse",
            ["tool_name"] = toolName,
            ["tool_input"] = toolInput,
        }.ToJsonString();
}
