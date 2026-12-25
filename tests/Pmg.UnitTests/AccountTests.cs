using Pmg.Application;
using Xunit;

namespace Pmg.UnitTests;

public class AccountTests
{
    [Fact]
    public void FinalAdminCannotBeDisabledByAnotherActor()
    {
        var admin = new UserDetails("1", "admin@example.invalid", "Admin", [Roles.Admin], true);
        var change = new AccountChange.Edit(new EditUser(null, false));
        Assert.Equal(409, Assert.Throws<AccountError>(() => change.Validate(admin, "2", 1)).Status);
        change.Validate(admin, "2", 2);
    }

    [Fact]
    public void RejectsEmptyAndRepeatedRoles()
    {
        Assert.Throws<AccountError>(() => Roles.Validate([]));
        Assert.Throws<AccountError>(() => Roles.Validate([Roles.Admin, Roles.Admin]));
    }
}
