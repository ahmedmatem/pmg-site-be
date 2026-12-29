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
        services.AddAccounts(development);
        services.AddSingleton(new DocumentFormats(configuration.GetValue("Documents:MaxBytes", DocumentFormats.Limit),
            configuration["Documents:Formats"] ?? "pdf,docx,xlsx"));
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IDocumentService, DocumentService>();
        services.AddScoped<IDocumentFiles, DocumentFiles>();
        services.AddScoped<IDocumentTransfers, DocumentTransfers>();
        services.AddScoped<IPageRepository, PageRepository>();
        services.AddScoped<IPageService, PageService>();
        services.AddScoped<INavigationService, NavigationService>();
        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<INewsRepository, NewsRepository>();
        services.AddScoped<INewsService, NewsService>();
        services.AddStorage(configuration, development);
        services.AddScoped<ICoverTransfer, CoverTransfer>();
        return services.AddScoped<IDatabaseReadiness>(sp => sp.GetRequiredService<PmgSiteDbContext>());
    }
}
