
namespace Pmg.Application;

public static class Roles
{
    public const string Admin = "Admin", Publisher = "Publisher", Editor = "Editor";

    public static void Validate(string[] roles)
    {
        if (roles.Length is < 1 or > 3 || roles.Distinct().Count() != roles.Length ||
            roles.Any(role => role is not (Admin or Publisher or Editor)))
            throw new AccountError(400, "Specify distinct supported roles.");
    }
}
