namespace Pmg.Application;

public sealed class PageError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
