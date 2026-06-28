using Microsoft.EntityFrameworkCore;
using Verdict.SharedKernel;

namespace Verdict.Modules.Tenancy.Persistence;

internal sealed class TenancyReadinessProbe : IReadinessProbe
{
    private readonly TenancyDbContext _dbContext;

    public TenancyReadinessProbe(TenancyDbContext dbContext) => _dbContext = dbContext;

    public string Name => "tenancy-database";

    public ValueTask<bool> IsReadyAsync(CancellationToken cancellationToken) =>
        new(_dbContext.Database.CanConnectAsync(cancellationToken));
}
