using Verdict.Modules.Audit.Contracts;
using Verdict.Modules.Audit.Domain;

namespace Verdict.Modules.Audit.Persistence;

internal sealed class DecisionAuditWriter : IDecisionAuditWriter
{
    private readonly AuditDbContext _dbContext;

    public DecisionAuditWriter(AuditDbContext dbContext) => _dbContext = dbContext;

    public async Task RecordAsync(DecisionAuditEntry entry, CancellationToken cancellationToken = default)
    {
        _dbContext.DecisionRecords.Add(new AuditRecord(
            entry.DecisionId,
            entry.Tenant,
            entry.Subject,
            entry.Action,
            entry.ResourceType,
            entry.Allowed,
            entry.Reason,
            entry.DecidedAt));

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
