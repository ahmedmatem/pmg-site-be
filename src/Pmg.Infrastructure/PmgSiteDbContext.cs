using Microsoft.EntityFrameworkCore;
using Pmg.Application;

namespace Pmg.Infrastructure;

public sealed class PmgSiteDbContext(DbContextOptions<PmgSiteDbContext> options)
    : DbContext(options), IDatabaseReadiness
{
    public Task<bool> CanConnectAsync(CancellationToken cancellationToken) =>
        Database.CanConnectAsync(cancellationToken);
}
