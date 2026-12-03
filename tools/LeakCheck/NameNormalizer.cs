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
/// Splits text into words and normalizes names (normalization version 2). A word is a run of
/// letters, combining marks, digits, apostrophes and hyphens, with leading and trailing
/// apostrophes and hyphens trimmed. Version 2 adds joined forms and the split into word parts.
/// </summary>
public static class NameNormalizer
{
    /// <summary>The normalization version written into the hash file header.</summary>
    public const int Version = 2;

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

    /// <summary>
    /// Splits each word at hyphens and at every lowercase-to-uppercase boundary, for the matcher's
    /// second pass. Each part keeps its own position and is normalized like a word, with leading and
    /// trailing apostrophes and hyphens trimmed; empty parts are dropped.
    /// </summary>
    public static IReadOnlyList<Word> SplitWordParts(string text, IReadOnlyList<Word> words)
    {
        var parts = new List<Word>();
        foreach (Word word in words)
        {
            int partStart = word.Start;
            int index = word.Start;
            bool previousLower = false;
            while (index < word.End)
            {
                if (IsHyphen(text[index]))
                {
                    AddPart(text, word, partStart, index, parts);
                    index++;
                    partStart = index;
                    previousLower = false;
                    continue;
                }

                if (!Rune.TryGetRuneAt(text, index, out Rune rune))
                {
                    index++;
                    previousLower = false;
                    continue;
                }

                if (previousLower && Rune.IsUpper(rune))
                {
                    AddPart(text, word, partStart, index, parts);
                    partStart = index;
                }

                previousLower = Rune.IsLower(rune);
                index += rune.Utf16SequenceLength;
            }

            AddPart(text, word, partStart, word.End, parts);
        }

        return parts;
    }

    /// <summary>Normalizes a whole name: its normalized words joined with one space.</summary>
    public static string NormalizeName(string name) =>
        string.Join(' ', SplitWords(name).Select(word => word.Normalized));

    /// <summary>SHA-256 of the UTF-8 bytes of an already normalized name, as lowercase hex.</summary>
    public static string HashNormalized(string normalizedName) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedName)));

    private static void AddPart(string text, Word word, int start, int end, List<Word> parts)
    {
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
            parts.Add(new Word(start, end, word.Line, word.Column + (start - word.Start), NormalizeWord(raw), StartsWithUppercaseLetter(raw)));
        }
    }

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

    private static bool IsHyphen(char c) => c is '-' or '\u2010' or '\u2011';

    private static bool IsApostropheOrHyphen(char c) =>
        c is '\'' or '\u2018' or '\u2019' or '-' or '\u2010' or '\u2011';
}
