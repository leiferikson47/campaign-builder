namespace CampaignBuilder.LeakCheck;

/// <summary>
/// One file's content as read for a scan. Content is null when there is nothing to scan (the file
/// was deleted, or it isn't a regular file). Missing is true when git couldn't find the object at
/// all, which the scan treats as a tool error rather than skipping the file without a word.
/// SkipReason, when set, says why a working-tree file has no content; the scan reports it as a note.
/// </summary>
public readonly record struct GitObject(byte[]? Content, bool Missing, string? SkipReason = null);
