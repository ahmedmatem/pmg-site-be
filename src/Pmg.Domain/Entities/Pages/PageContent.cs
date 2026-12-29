namespace Pmg.Domain;

public sealed record PageContent(string Title, string Summary, string Text, string? SeoTitle,
    string? SeoDescription, Guid? ParentId, int Order);

public static class PageHierarchy
{
    public static bool Allows(Guid id, Guid? parent, IReadOnlyDictionary<Guid, Guid?> graph, int limit = int.MaxValue)
    {
        var seen = new HashSet<Guid> { id };
        while (parent is Guid next)
        {
            if (!seen.Add(next) || seen.Count > limit || !graph.TryGetValue(next, out parent))
                return false;
        }
        return true;
    }
}
