using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Pmg.Application;
using Pmg.Infrastructure;
using Xunit;

namespace Pmg.IntegrationTests;

public sealed class StorageMigrationTests : PostgresApi
{
    [PostgresFact]
    public async Task ExistingImagesKeepIdsAndReceiveDistinctKeys()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PmgSiteDbContext>();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("AddNews");
        var owner = await db.Users.Select(u => u.Id).SingleAsync();
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };
        foreach (var id in ids)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "NewsImages" ("Id","OwnerId","Bytes","Width","Height","UploadedAt")
                VALUES ({id},{owner},12,1,1,now())
                """);
        await migrator.MigrateAsync();
        var actual = await db.NewsImages.AsNoTracking().ToDictionaryAsync(i => i.Id);
        foreach (var id in ids) Assert.Equal($"news/{id:N}.webp", actual[id].StorageKey);
    }

    [PostgresFact]
    public async Task CategoryAccessIsEnforcedWithoutController()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var news = scope.ServiceProvider.GetRequiredService<INewsService>();
        var error = await Assert.ThrowsAsync<NewsError>(() =>
            news.CategoryAsync(new("publisher", true, false), null, new("Test"), default));
        Assert.Equal(403, error.Status);
    }
}
