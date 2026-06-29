using Verdict.Modules.AccessModel.Contracts;
using Verdict.Modules.Audit.Contracts;
using Verdict.Modules.Decision.Contracts;
using Verdict.Modules.Decision.Domain;
using Verdict.SharedKernel;

namespace Verdict.Modules.Decision.Application;

internal sealed class DecisionService : IDecisionService
{
    private readonly ISubjectAccessReader _accessReader;
    private readonly IDecisionAuditWriter _auditWriter;

    public DecisionService(ISubjectAccessReader accessReader, IDecisionAuditWriter auditWriter)
    {
        _accessReader = accessReader;
        _auditWriter = auditWriter;
    }

    public async Task<DecisionResult> DecideAsync(
        TenantId tenant,
        DecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        var subject = new SubjectId(request.Subject);

        var subjectAccess = await _accessReader.GetSubjectAccessAsync(tenant, subject, cancellationToken);

        var outcome = DecisionEvaluator.Evaluate(
            new RequestedAccess(request.Action, request.ResourceType),
            subjectAccess);

        var decisionId = Guid.NewGuid();
        var decidedAt = DateTimeOffset.UtcNow;

        var entry = new DecisionAuditEntry(
            tenant,
            request.Subject,
            request.Action,
            request.ResourceType,
            outcome.Allowed,
            outcome.Reason.ToString(),
            decisionId,
            decidedAt);

        await _auditWriter.RecordAsync(entry, cancellationToken);

        return new DecisionResult(outcome.Allowed, outcome.Reason, decisionId, decidedAt);
    }
}
