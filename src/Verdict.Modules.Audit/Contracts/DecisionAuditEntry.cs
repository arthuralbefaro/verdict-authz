using Verdict.SharedKernel;

namespace Verdict.Modules.Audit.Contracts;

public sealed record DecisionAuditEntry(
    TenantId Tenant,
    string Subject,
    string Action,
    string ResourceType,
    bool Allowed,
    string Reason,
    Guid DecisionId,
    DateTimeOffset DecidedAt);
