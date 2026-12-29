namespace Pmg.Application;

public sealed class DocumentError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
