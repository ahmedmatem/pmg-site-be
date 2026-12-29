namespace Pmg.Domain;

public sealed class MainMenu
{
    public int Id { get; init; } = 1;
    public Guid Version { get; set; }
    public string Working { get; set; } = "[]";
    public string Live { get; set; } = "[]";
}
