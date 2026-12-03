namespace CampaignBuilder.LeakCheck;

/// <summary>
/// Collects the findings and notes of one run and writes them out. Findings give positions and
/// hash prefixes only, never the matched text.
/// </summary>
public sealed class Report
{
    private readonly List<string> _findings = [];
    private readonly List<string> _notes = [];

    public bool HasFindings => _findings.Count > 0;

    /// <summary>True if at least one finding is for the authorship rule.</summary>
    public bool HasAuthorshipFindings { get; private set; }

    /// <summary>Adds one finding per hit, as "location:line:column length=N hash=xxxxxxxx".</summary>
    public void AddHits(string location, IEnumerable<Hit> hits)
    {
        foreach (Hit hit in hits)
        {
            _findings.Add($"{location}:{hit.Line}:{hit.Column} length={hit.Length} hash={hit.HashPrefix}");
        }
    }

    /// <summary>Adds one finding per line that breaks the authorship rule, as "location:line rule: authorship".</summary>
    public void AddAuthorshipFindings(string location, IEnumerable<int> lines)
    {
        foreach (int line in lines)
        {
            _findings.Add($"{location}:{line} rule: {Authorship.RuleName}");
            HasAuthorshipFindings = true;
        }
    }

    /// <summary>Adds a finding that is not a name hit, such as a tracked file that matches .gitignore.</summary>
    public void AddFinding(string finding) => _findings.Add(finding);

    /// <summary>Adds a note that doesn't change the result, such as a skipped binary file.</summary>
    public void AddNote(string note) => _notes.Add(note);

    /// <summary>Writes the notes, then the findings, then the count.</summary>
    public void WriteTo(TextWriter writer)
    {
        foreach (string note in _notes)
        {
            writer.WriteLine(note);
        }

        foreach (string finding in _findings)
        {
            writer.WriteLine(finding);
        }

        writer.WriteLine($"{_findings.Count} finding(s)");
    }
}
