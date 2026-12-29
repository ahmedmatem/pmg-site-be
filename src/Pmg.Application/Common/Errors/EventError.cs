namespace Pmg.Application;

public sealed class EventError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
