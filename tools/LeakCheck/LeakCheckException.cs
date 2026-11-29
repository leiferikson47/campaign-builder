namespace CampaignBuilder.LeakCheck;

/// <summary>
/// A tool error: the check could not run, so it counts as a failure (exit code 2).
/// Its message never holds text taken from the scanned input.
/// </summary>
public sealed class LeakCheckException(string message) : Exception(message);
