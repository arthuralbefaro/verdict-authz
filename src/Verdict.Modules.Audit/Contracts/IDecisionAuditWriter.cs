namespace Verdict.Modules.Audit.Contracts;

public interface IDecisionAuditWriter
{
    Task RecordAsync(DecisionAuditEntry entry, CancellationToken cancellationToken = default);
}
