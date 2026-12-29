namespace Pmg.Application;

public static class DocumentRules
{
    public static string Plain(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.IndexOfAny(['<', '>', '\0']) >= 0)
            throw new DocumentError(400, "Provide nonempty plain text without markup.");
        return value.Trim();
    }
}
