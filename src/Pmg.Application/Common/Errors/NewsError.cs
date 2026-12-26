
namespace Pmg.Application;

public sealed class NewsError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
