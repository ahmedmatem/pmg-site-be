using Pmg.Domain;

namespace Pmg.Application;

public static class PageRules
{
    public static string Plain(string value, int limit)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > limit || value.IndexOfAny(['<', '>', '\0']) >= 0)
            throw new PageError(400, $"Expected plain text of 1–{limit} characters.");
        return value.Trim();
    }

    public static PageContent Content(PageInput input) => new(Plain(input.Title, 200), Plain(input.Summary, 500),
        Plain(input.Text, 50000), input.SeoTitle == null ? null : Plain(input.SeoTitle, 200),
        input.SeoDescription == null ? null : Plain(input.SeoDescription, 500), input.ParentId, input.Order);

    public static MenuItem[] Menu(MenuItem[] items)
    {
        if (items is not { Length: <= 100 }) throw new PageError(400, "At most 100 menu items.");
        var graph = new Dictionary<Guid, Guid?>();
        foreach (var item in items)
            if (item == null || item.Id == Guid.Empty || item.Order < 0 || !graph.TryAdd(item.Id, item.ParentId))
                throw new PageError(400, "Expected unique menu IDs and nonnegative order.");
        if (items.Any(i => !PageHierarchy.Allows(i.Id, i.ParentId, graph, 3)))
            throw new PageError(400, "Invalid menu parent, cycle or depth.");
        return items.Select(i => i with { Label = Plain(i.Label, 120) }).ToArray();
    }
}
