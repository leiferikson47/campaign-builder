namespace CampaignBuilder.LeakCheck;

/// <summary>
/// Names the SRD itself prints, so they are public even though a book also uses them.
/// A name on this list is never a hit and is never hashed.
/// </summary>
public sealed class AllowList
{
    public AllowList(IEnumerable<string> names)
    {
        NormalizedNames = names
            .Select(NameNormalizer.NormalizeName)
            .Where(name => name.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The allowed names, normalized.</summary>
    public IReadOnlySet<string> NormalizedNames { get; }

    /// <summary>Reads an allow-list file: one name per line; blank lines and # comments are skipped.</summary>
    public static AllowList Load(string path) => new(ListFile.ReadEntries(path, "allow-list"));
}
