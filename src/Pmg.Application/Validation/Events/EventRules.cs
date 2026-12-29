using System.Globalization;
using System.Text.RegularExpressions;

namespace Pmg.Application;

public static class EventRules
{
    public static string Plain(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.IndexOfAny(['<', '>', '\0']) >= 0)
            throw new EventError(400, "Provide nonempty plain text without markup.");
        return value.Trim();
    }

    public static DateTime Instant(string value)
    {
        // Match PostgreSQL microsecond precision, never infer the server's local zone.
        if (value is not { Length: <= 32 } ||
            !Regex.IsMatch(value, @"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}(:[0-9]{2}(\.[0-9]{1,6})?)?(Z|[+-][0-9]{2}:[0-9]{2})\z") ||
            !DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant) ||
            instant.UtcDateTime == DateTime.MinValue)
            throw new EventError(400, "Expected ISO 8601 with Z or an explicit offset.");
        return instant.UtcDateTime;
    }
}
