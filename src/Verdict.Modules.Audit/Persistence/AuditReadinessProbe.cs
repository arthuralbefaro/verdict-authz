using Microsoft.EntityFrameworkCore;
using Verdict.SharedKernel;

namespace Verdict.Modules.Audit.Persistence;

internal sealed class AuditReadinessProbe : IReadinessProbe
{
    private readonly AuditDbContext _dbContext;

    public AuditReadinessProbe(AuditDbContext dbContext) => _dbContext = dbContext;

    public string Name => "audit-database";

    public ValueTask<bool> IsReadyAsync(CancellationToken cancellationToken) =>
        new(_dbContext.Database.CanConnectAsync(cancellationToken));
}
