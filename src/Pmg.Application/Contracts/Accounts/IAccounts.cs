using System.Security.Claims;

namespace Pmg.Application;

public interface IAccounts
{
    Task BootstrapAsync(string email, string password, CancellationToken ct);
    Task LoginAsync(Login input);
    Task LogoutAsync();
    Task<CurrentUser> MeAsync(ClaimsPrincipal actor);
    Task<UserPage> ListAsync(string? search, int page, int pageSize, CancellationToken ct);
    Task<UserDetails> GetAsync(string id);
    Task<UserDetails> CreateAsync(ClaimsPrincipal actor, CreateUser input, CancellationToken ct);
    Task ChangeAsync(ClaimsPrincipal actor, string id, AccountChange change, CancellationToken ct);
}
