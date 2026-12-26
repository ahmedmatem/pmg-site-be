
namespace Pmg.Application;

public sealed class AccountError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
