using Verdict.Modules.AccessModel.Contracts;
using Verdict.Modules.Decision.Contracts;
using Verdict.Modules.Decision.Domain;
using Verdict.SharedKernel;

namespace Verdict.Modules.Decision.Application;

internal sealed class DecisionService : IDecisionService
{
    private readonly ISubjectAccessReader _accessReader;

    public DecisionService(ISubjectAccessReader accessReader) => _accessReader = accessReader;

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

        return new DecisionResult(outcome.Allowed, outcome.Reason, Guid.NewGuid(), DateTimeOffset.UtcNow);
    }
}
