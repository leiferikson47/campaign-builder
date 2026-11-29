using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CampaignBuilder.LeakCheck;

/// <summary>
/// One word found in a text: its 0-based start and end index, its 1-based line and column,
/// its normalized form, and whether its first letter is uppercase in the text.
/// </summary>
public readonly record struct Word(int Start, int End, int Line, int Column, string Normalized, bool StartsUppercase);

/// <summary>
/// Splits text into words and normalizes names (normalization version 1). A word is a run of
/// letters, combining marks, digits, apostrophes and hyphens, with leading and trailing
/// apostrophes and hyphens trimmed.
/// </summary>
public static class NameNormalizer
{
    /// <summary>The normalization version written into the hash file header.</summary>
    public const int Version = 1;

    /// <summary>Splits text into words, in order. A line break separates words like a space.</summary>
    public static IReadOnlyList<Word> SplitWords(string text)
    {
        var words = new List<Word>();
        int line = 1;
        int lineStart = 0;
        int index = 0;
        while (index < text.Length)
        {
            int length = WordCharLength(text, index);
            if (length == 0)
            {
                if (text[index] == '\n')
                {
                    line++;
                    lineStart = index + 1;
                }

                index++;
                continue;
            }

            int start = index;
            while (index < text.Length && (length = WordCharLength(text, index)) > 0)
            {
                index += length;
            }

            int end = index;
            while (start < end && IsApostropheOrHyphen(text[start]))
            {
                start++;
            }

            while (end > start && IsApostropheOrHyphen(text[end - 1]))
            {
                end--;
            }

            if (start < end)
            {
                string raw = text[start..end];
                words.Add(new Word(start, end, line, start - lineStart + 1, NormalizeWord(raw), StartsWithUppercaseLetter(raw)));
            }
        }

        return words;
    }

    /// <summary>Normalizes a whole name: its normalized words joined with one space.</summary>
    public static string NormalizeName(string name) =>
        string.Join(' ', SplitWords(name).Select(word => word.Normalized));

    /// <summary>SHA-256 of the UTF-8 bytes of an already normalized name, as lowercase hex.</summary>
    public static string HashNormalized(string normalizedName) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedName)));

    private static string NormalizeWord(string raw)
    {
        var builder = new StringBuilder(raw.Normalize(NormalizationForm.FormC));
        for (int i = 0; i < builder.Length; i++)
        {
            builder[i] = builder[i] switch
            {
                '\u2018' or '\u2019' => '\'',
                '\u2010' or '\u2011' => '-',
                char other => other,
            };
        }

        return builder.ToString().ToLowerInvariant();
    }

    private static bool StartsWithUppercaseLetter(string raw)
    {
        foreach (Rune rune in raw.EnumerateRunes())
        {
            if (Rune.IsLetter(rune))
            {
                return Rune.IsUpper(rune);
            }
        }

        return false;
    }

    private static int WordCharLength(string text, int index)
    {
        if (IsApostropheOrHyphen(text[index]))
        {
            return 1;
        }

        if (!Rune.TryGetRuneAt(text, index, out Rune rune))
        {
            return 0;
        }

        return Rune.GetUnicodeCategory(rune) switch
        {
            UnicodeCategory.UppercaseLetter
                or UnicodeCategory.LowercaseLetter
                or UnicodeCategory.TitlecaseLetter
                or UnicodeCategory.ModifierLetter
                or UnicodeCategory.OtherLetter
                or UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark
                or UnicodeCategory.EnclosingMark
                or UnicodeCategory.DecimalDigitNumber => rune.Utf16SequenceLength,
            _ => 0,
        };
    }

    private static bool IsApostropheOrHyphen(char c) =>
        c is '\'' or '\u2018' or '\u2019' or '-' or '\u2010' or '\u2011';
}
