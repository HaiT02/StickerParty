using System.Text;

namespace StickerParty.Domain.Players;

/// <summary>
/// Keeps slurs, sexual words and the worst swearing out of nicknames and user names.
/// It looks through common tricks (capitals, spaces, dots, "4" for "a", "0" for "o"), but it is
/// a filter, not a moderator: it stops the obvious cases while letting ordinary names through.
/// </summary>
public static class NameFilter
{
    // Blocked wherever they appear, even inside other letters ("xXfuckXx"). Only words that are
    // not hidden inside innocent words belong here.
    private static readonly string[] BlockedAnywhere =
    [
        // English
        "nigger", "nigga", "faggot", "fuck", "motherf", "whore", "bitch", "porn", "penis",
        "vagina", "dildo", "jizz", "blowjob", "handjob", "hitler", "pedophil", "paedophil",
        // Swedish
        "fitta", "knulla", "runka", "svartskalle", "blatte", "horunge", "pedofil",
    ];

    // Blocked only as whole words, because they also hide inside innocent words
    // ("class", "Dickens", "peacock", "grape", "therapist", "analysis", "Sussex", "spice",
    // and the Swedish "slutspel" and "negera").
    private static readonly HashSet<string> BlockedWords = new(StringComparer.Ordinal)
    {
        // English
        "cunt", "cunts", "cock", "cocks", "dick", "dicks", "pussy", "ass", "arse", "anal", "anus",
        "sex", "rape", "raped", "cum", "tits", "boob", "boobs", "nazi", "nazis", "retard", "retards",
        "spic", "chink", "kike", "fag", "fags", "pedo", "kkk", "1488", "slut", "sluts", "rapist",
        // Swedish
        "hora", "horor", "kuk", "kukar", "mongo", "nazist", "nazister", "neger", "negrer",
    };

    // Common look-alike characters, mapped to the letter they stand for.
    private static readonly Dictionary<char, char> LookAlikes = new()
    {
        ['0'] = 'o', ['1'] = 'i', ['3'] = 'e', ['4'] = 'a', ['5'] = 's', ['7'] = 't',
        ['@'] = 'a', ['$'] = 's', ['!'] = 'i', ['|'] = 'i',
    };

    // Hate symbols that are single characters.
    private static readonly char[] BlockedSymbols = ['卐', '卍'];

    public static bool IsAllowed(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (name.IndexOfAny(BlockedSymbols) >= 0)
        {
            return false;
        }

        var lower = name.ToLowerInvariant();

        // Numbers are checked before look-alikes turn them into letters.
        if (Words(lower).Any(BlockedWords.Contains))
        {
            return false;
        }

        var mapped = new string(lower.Select(c => LookAlikes.TryGetValue(c, out var letter) ? letter : c).ToArray());
        if (Words(mapped).Any(BlockedWords.Contains))
        {
            return false;
        }

        // "f.u.c.k" and "f u c k" become "fuck". Stretched letters ("fuuuck") are squeezed too, but
        // only for words without double letters, so "profitable" does not turn into "fita".
        var letters = new string(mapped.Where(char.IsLetter).ToArray());
        var squeezed = Squeeze(letters);
        return !BlockedAnywhere.Any(word =>
            letters.Contains(word, StringComparison.Ordinal) ||
            (Squeeze(word) == word && squeezed.Contains(word, StringComparison.Ordinal)));
    }

    /// <summary>
    /// For longer text such as prompts: every word is checked on its own, so words next to each
    /// other cannot add up to a blocked one ("Bob itches").
    /// </summary>
    public static bool IsAllowedText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).All(IsAllowed);
    }

    private static IEnumerable<string> Words(string text) =>
        SplitWhere(text, c => !char.IsLetterOrDigit(c));

    private static IEnumerable<string> SplitWhere(string text, Func<char, bool> isSeparator)
    {
        var word = new StringBuilder();
        foreach (var c in text)
        {
            if (isSeparator(c))
            {
                if (word.Length > 0)
                {
                    yield return word.ToString();
                    word.Clear();
                }
            }
            else
            {
                word.Append(c);
            }
        }

        if (word.Length > 0)
        {
            yield return word.ToString();
        }
    }

    private static string Squeeze(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (result.Length == 0 || result[^1] != c)
            {
                result.Append(c);
            }
        }

        return result.ToString();
    }
}
