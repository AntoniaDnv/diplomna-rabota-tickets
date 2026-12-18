using System.Text.RegularExpressions;
using QueuEase.Data.Common;

namespace QueuEase.Services.Common;

// Latin "A" and Cyrillic "А" are different characters, but nobody can tell A007 from А007 on the board.
// Two such prefixes in one location would be confusing, so they count as the same.
public static class PrefixRules
{
    private const string Cyrillic = "АВЕКМНОРСТУХ";
    private const string Latin = "ABEKMHOPCTYX";

    public static bool IsValid(string prefix)
    {
        return Regex.IsMatch(prefix, DataConstants.PrefixPattern);
    }

    public static bool LookTheSame(string first, string second)
    {
        return ToLatin(first) == ToLatin(second);
    }

    private static string ToLatin(string prefix)
    {
        return string.Concat(prefix.Select(letter =>
        {
            var index = Cyrillic.IndexOf(letter);
            return index >= 0 ? Latin[index] : letter;
        }));
    }
}
