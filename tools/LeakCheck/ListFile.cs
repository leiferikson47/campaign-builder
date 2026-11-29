namespace CampaignBuilder.LeakCheck;

/// <summary>Reads the tool's plain-text list files, turning file errors into tool errors.</summary>
public static class ListFile
{
    /// <summary>Reads every line. Throws LeakCheckException if the file is missing or unreadable.</summary>
    public static string[] ReadLines(string path, string description)
    {
        try
        {
            return File.ReadAllLines(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new LeakCheckException($"the {description} was not found: {path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new LeakCheckException($"the {description} could not be read: {path}");
        }
    }

    /// <summary>Reads the entries: trimmed lines, skipping blank lines and lines starting with #.</summary>
    public static IReadOnlyList<string> ReadEntries(string path, string description) =>
        ReadLines(path, description)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToList();
}
