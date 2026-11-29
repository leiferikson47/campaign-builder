namespace CampaignBuilder.LeakCheck;

/// <summary>A Claude Code hook's answer: allow, or block with a reason that goes to stderr.</summary>
public readonly record struct HookDecision(bool Allowed, string Reason)
{
    public static HookDecision Allow { get; } = new(true, string.Empty);

    public static HookDecision Block(string reason) => new(false, reason);
}
