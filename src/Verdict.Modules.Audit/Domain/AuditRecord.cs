using Verdict.SharedKernel;

namespace Verdict.Modules.Audit.Domain;

internal sealed class AuditRecord : ITenantOwned
{
    public AuditRecord(
        Guid decisionId,
        TenantId tenantId,
        string subject,
        string action,
        string resourceType,
        bool allowed,
        string reason,
        DateTimeOffset decidedAt)
    {
        DecisionId = decisionId;
        TenantId = tenantId;
        Subject = subject;
        Action = action;
        ResourceType = resourceType;
        Allowed = allowed;
        Reason = reason;
        DecidedAt = decidedAt;
    }

    public Guid DecisionId { get; private set; }

    public TenantId TenantId { get; private set; }

    public string Subject { get; private set; }

    public string Action { get; private set; }

    public string ResourceType { get; private set; }

    public bool Allowed { get; private set; }

    public string Reason { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }
}
