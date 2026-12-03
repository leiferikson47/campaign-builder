using System.Reflection;

namespace CampaignBuilder.Architecture.Tests;

/// <summary>
/// The no-global-mutable-state rule (design doc 1.5): every static field is const, or readonly and of
/// an allowed immutable type, and no static property has a setter. Types and members made by a compiler
/// are skipped by name (see IsSkipped). Exemptions are "Namespace.Type.Member: reason" lines (nested types use +); an exemption
/// that matches no offending member is itself a problem, so the list can't go stale.
/// </summary>
internal static class GlobalStateCheck
{
    private const BindingFlags DeclaredStatic =
        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly HashSet<Type> AllowedTypes =
    [
        typeof(string), typeof(decimal), typeof(DateTime), typeof(DateTimeOffset), typeof(TimeSpan), typeof(Guid),
    ];

    /// <summary>Returns one message per offending member, malformed exemption line and stale exemption.</summary>
    public static IReadOnlyList<string> FindProblems(IEnumerable<Type> types, IReadOnlyList<string> exemptionLines)
    {
        var problems = new List<string>();
        Dictionary<string, bool> exemptions = ParseExemptions(exemptionLines, problems);
        foreach (Type type in types.Where(type => !IsSkipped(type)))
        {
            foreach (FieldInfo field in type.GetFields(DeclaredStatic).Where(field => !IsSkipped(field)))
            {
                string? reason = field.IsLiteral ? null
                    : !field.IsInitOnly ? "static field is not readonly"
                    : !IsAllowedType(field.FieldType) ? $"static readonly field of type {field.FieldType}, which is not an allowed immutable type"
                    : null;
                Add(type, field.Name, reason, exemptions, problems);
            }

            foreach (PropertyInfo property in type.GetProperties(DeclaredStatic).Where(property => !IsSkipped(property)))
            {
                string? reason = property.GetSetMethod(nonPublic: true) is null ? null : "static property has a setter";
                Add(type, property.Name, reason, exemptions, problems);
            }
        }

        foreach ((string member, bool used) in exemptions)
        {
            if (!used)
            {
                problems.Add($"{member}: exemption matches no offending member (remove it from global-state-exemptions.txt)");
            }
        }

        return problems;
    }

    /// <summary>
    /// True if a compiler made this type or member: its own name, or the name of any type it sits in,
    /// starts with "&lt;" (the C# compiler) or "!" (Avalonia's XAML compiler). Neither character is legal in a
    /// C# identifier, so hand-written code can't use this skip. [CompilerGenerated] is deliberately not
    /// used, because it can be written by hand.
    /// </summary>
    internal static bool IsSkipped(MemberInfo member) =>
        member.Name.StartsWith('<')
        || member.Name.StartsWith('!')
        || (member.DeclaringType is Type declaring && IsSkipped(declaring));

    private static void Add(Type type, string memberName, string? reason, Dictionary<string, bool> exemptions, List<string> problems)
    {
        if (reason is null)
        {
            return;
        }

        string member = $"{type.FullName}.{memberName}";
        if (exemptions.ContainsKey(member))
        {
            exemptions[member] = true;
        }
        else
        {
            problems.Add($"{member}: {reason}");
        }
    }

    private static Dictionary<string, bool> ParseExemptions(IReadOnlyList<string> lines, List<string> problems)
    {
        var exemptions = new Dictionary<string, bool>(StringComparer.Ordinal);
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            int colon = line.IndexOf(": ", StringComparison.Ordinal);
            string member = colon > 0 ? line[..colon].Trim() : string.Empty;
            string reason = colon > 0 ? line[(colon + 2)..].Trim() : string.Empty;
            if (member.Length == 0 || !member.Contains('.') || reason.Length == 0)
            {
                problems.Add($"global-state-exemptions.txt line {i + 1} is not \"Namespace.Type.Member: reason\"");
            }
            else if (!exemptions.TryAdd(member, false))
            {
                problems.Add($"global-state-exemptions.txt line {i + 1} repeats an exemption for {member}");
            }
        }

        return exemptions;
    }

    private static bool IsAllowedType(Type type) => type.IsPrimitive || type.IsEnum || AllowedTypes.Contains(type);
}
