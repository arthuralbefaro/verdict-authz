using Microsoft.EntityFrameworkCore;
using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Persistence;

internal sealed class AccessModelReadinessProbe : IReadinessProbe
{
    private readonly AccessModelDbContext _dbContext;

    public AccessModelReadinessProbe(AccessModelDbContext dbContext) => _dbContext = dbContext;

    public string Name => "access-model-database";

    public ValueTask<bool> IsReadyAsync(CancellationToken cancellationToken) =>
        new(_dbContext.Database.CanConnectAsync(cancellationToken));
}
