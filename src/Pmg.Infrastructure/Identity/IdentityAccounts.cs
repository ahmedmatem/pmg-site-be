using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pmg.Application;

namespace Pmg.Infrastructure;

internal sealed class IdentityAccounts(PmgSiteDbContext db, UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles, SignInManager<ApplicationUser> sessions) : IAccounts
{
    // One transaction lock across API instances. Read the actor again after waiting.
    private async Task<T> WriteAsync<T>(ClaimsPrincipal? actor, Func<Task<T>> action, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(71642002)", ct);
        db.ChangeTracker.Clear();
        if (actor != null)
        {
            var current = await sessions.ValidateSecurityStampAsync(actor);
            if (current is not { IsActive: true } || !await users.IsInRoleAsync(current, Roles.Admin))
                throw new AccountError(403, "Administrator access required.");
        }

        var result = await action();
        await tx.CommitAsync(ct);
        return result;
    }

    private static void Check(IdentityResult result)
    {
        if (result.Succeeded) return;
        if (result.Errors.Any(e => e.Code.StartsWith("Duplicate") || e.Code == "ConcurrencyFailure"))
            throw new AccountError(409, "Account conflict.");
        throw new AccountError(400, "Invalid account details or password policy violation.");
    }

    public Task BootstrapAsync(string email, string password, CancellationToken ct) =>
        WriteAsync(null, async () =>
        {
            foreach (var name in new[] { Roles.Admin, Roles.Publisher, Roles.Editor })
                if (!await roles.RoleExistsAsync(name))
                    Check(await roles.CreateAsync(new IdentityRole(name)));

            var existing = await users.FindByEmailAsync(email);
            if (existing is { IsActive: true } && await users.IsInRoleAsync(existing, Roles.Admin))
                return false;
            if (existing != null || await db.Users.AnyAsync(ct))
                throw new AccountError(409, "Bootstrap requires an empty user store or the existing active administrator.");

            await InsertAsync(new CreateUser(email, "Administrator", password, [Roles.Admin]));
            return true;
        }, ct);

    private async Task<UserDetails> InsertAsync(CreateUser input)
    {
        Roles.Validate(input.Roles);
        if (await users.FindByEmailAsync(input.Email) != null)
            throw new AccountError(409, "Email already registered.");
        var user = new ApplicationUser
        {
            Email = input.Email, UserName = input.Email, DisplayName = input.DisplayName.Trim()
        };
        Check(await users.CreateAsync(user, input.Password));
        Check(await users.AddToRolesAsync(user, input.Roles));
        return await DetailsAsync(user);
    }

    public Task<UserDetails> CreateAsync(ClaimsPrincipal actor, CreateUser input, CancellationToken ct) =>
        WriteAsync(actor, () => InsertAsync(input), ct);

    public async Task LoginAsync(Login input)
    {
        var user = await users.FindByEmailAsync(input.Email);
        if (user is not { IsActive: true } ||
            !(await sessions.PasswordSignInAsync(user, input.Password, false, lockoutOnFailure: true)).Succeeded)
            throw new AccountError(401, "Invalid credentials.");
    }

    public Task LogoutAsync() => sessions.SignOutAsync();

    public async Task<CurrentUser> MeAsync(ClaimsPrincipal actor)
    {
        var user = await users.GetUserAsync(actor) ?? throw new AccountError(401, "Session expired.");
        return new(user.Id, user.Email!, user.DisplayName, [.. await users.GetRolesAsync(user)]);
    }

    private async Task<ApplicationUser> FindAsync(string id) =>
        await users.FindByIdAsync(id) ?? throw new AccountError(404, "Account not found.");

    private async Task<UserDetails> DetailsAsync(ApplicationUser user) =>
        new(user.Id, user.Email!, user.DisplayName, [.. await users.GetRolesAsync(user)], user.IsActive);

    public async Task<UserDetails> GetAsync(string id) => await DetailsAsync(await FindAsync(id));

    public async Task<UserPage> ListAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue || search?.Length > 256)
            throw new AccountError(400, "Invalid paging or search parameters.");
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(u => u.NormalizedEmail!.Contains(term) || u.DisplayName.ToUpper().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.NormalizedEmail).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new UserDetails(u.Id, u.Email!, u.DisplayName,
                (from link in db.UserRoles join role in db.Roles on link.RoleId equals role.Id
                 where link.UserId == u.Id select role.Name!).ToArray(), u.IsActive))
            .ToArrayAsync(ct);
        return new(items, page, pageSize, total);
    }

    public Task ChangeAsync(ClaimsPrincipal actor, string id, AccountChange change, CancellationToken ct) =>
        WriteAsync(actor, async () =>
        {
            var user = await FindAsync(id);
            var target = await DetailsAsync(user);
            var admins = await users.GetUsersInRoleAsync(Roles.Admin);
            change.Validate(target, users.GetUserId(actor)!, admins.Count(u => u.IsActive));

            switch (change)
            {
                case AccountChange.Edit(var patch):
                    user.DisplayName = patch.DisplayName?.Trim() ?? user.DisplayName;
                    user.IsActive = patch.IsActive ?? user.IsActive;
                    Check(await users.UpdateAsync(user));
                    break;
                case AccountChange.Assign(var names):
                    Check(await users.RemoveFromRolesAsync(user, target.Roles.Except(names)));
                    Check(await users.AddToRolesAsync(user, names.Except(target.Roles)));
                    break;
                case AccountChange.Reset(var password):
                    var token = await users.GeneratePasswordResetTokenAsync(user);
                    Check(await users.ResetPasswordAsync(user, token, password));
                    return true; // Identity rotates the stamp on reset.
            }
            Check(await users.UpdateSecurityStampAsync(user));
            return true;
        }, ct);
}
