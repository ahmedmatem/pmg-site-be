using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pmg.Application;

namespace Pmg.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services,
        IConfiguration configuration, bool development)
    {
        var connection = configuration.GetConnectionString("DefaultConnection");
        if (connection is null && development)
        {
            connection = new NpgsqlConnectionStringBuilder
            {
                Host = "127.0.0.1",
                Database = "schoolsite",
                Username = "schoolsite",
                Password = configuration["POSTGRES_PASSWORD"],
                Timeout = 3
            }.ConnectionString;
        }

        if (string.IsNullOrWhiteSpace(connection))
        {
            throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection before starting the API.");
        }

        NpgsqlConnectionStringBuilder settings;
        try
        {
            settings = new NpgsqlConnectionStringBuilder(connection);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            throw new InvalidOperationException("Invalid PostgreSQL connection string in ConnectionStrings:DefaultConnection.");
        }

        if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.Database)
            || string.IsNullOrWhiteSpace(settings.Username) || settings.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection requires Host, Database, Username and a valid port.");
        }

        services.AddDbContext<PmgSiteDbContext>(options => options.UseNpgsql(settings.ConnectionString));
        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 12;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddEntityFrameworkStores<PmgSiteDbContext>().AddDefaultTokenProviders();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "Pmg.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromHours(2);
            options.SlidingExpiration = false;
            options.Events.OnRedirectToLogin = ctx =>
            {
                ctx.Response.StatusCode = 401;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = ctx =>
            {
                ctx.Response.StatusCode = 403;
                return Task.CompletedTask;
            };
            options.Events.OnValidatePrincipal = async ctx =>
            {
                var signIn = ctx.HttpContext.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();
                if (await signIn.ValidateSecurityStampAsync(ctx.Principal) is not { IsActive: true })
                {
                    ctx.RejectPrincipal();
                    await signIn.SignOutAsync();
                }
            };
        });
        services.AddScoped<INewsService, NewsService>();
        services.AddSingleton<INewsImages, LocalNewsImages>();
        services.AddScoped<IAccounts, IdentityAccounts>();
        return services.AddScoped<IDatabaseReadiness>(sp => sp.GetRequiredService<PmgSiteDbContext>());
    }
}
