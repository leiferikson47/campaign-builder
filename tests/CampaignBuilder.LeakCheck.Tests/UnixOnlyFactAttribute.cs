namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>A test that runs on macOS and Linux only. On Windows it is skipped, and the skip message gives the reason.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class UnixOnlyFactAttribute : FactAttribute
{
    public UnixOnlyFactAttribute(string reason)
    {
        if (OperatingSystem.IsWindows())
        {
            Skip = reason;
        }
    }
}
