using System.Text;
using System.Text.RegularExpressions;

namespace Pmg.Application;

public static class NewsRules
{
    private const string Cyrillic = "абвгдежзийклмнопрстуфхцчшщъьюяѝ";
    private static readonly string[] Latin = "a b v g d e zh z i y k l m n o p r s t u f h ts ch sh sht a y yu ya i".Split();

    public static string Slug(string title)
    {
        var result = new StringBuilder();
        foreach (var ch in title.ToLowerInvariant())
        {
            var index = Cyrillic.IndexOf(ch);
            if (index >= 0) result.Append(Latin[index]);
            else result.Append(char.IsAsciiLetterOrDigit(ch) ? ch : '-');
        }
        var slug = Regex.Replace(result.ToString(), "-+", "-").Trim('-');
        if (slug.Length > 140) slug = slug[..140].TrimEnd('-');
        return slug switch { "" => "news", "categories" or "images" => slug + "-news", _ => slug };
    }

    public static string Plain(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.IndexOfAny(['<', '>', '\0']) >= 0)
            throw new NewsError(400, "Provide nonempty plain text without markup.");
        return value.Trim();
    }
}
