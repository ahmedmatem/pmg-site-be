using System.ComponentModel.DataAnnotations;

namespace Pmg.Application;

public class NewsQuery
{
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 20;
    [MaxLength(160), RegularExpression("^[a-z0-9]+(-[a-z0-9]+)*$")] public string? Category { get; set; }
    [MaxLength(120)] public string? Search { get; set; }

    public int Offset()
    {
        var offset = (long)(Page - 1) * PageSize;
        if (offset > int.MaxValue || Search?.Contains('\0') == true)
            throw new NewsError(400, "Invalid page or search.");
        return (int)offset;
    }
}
