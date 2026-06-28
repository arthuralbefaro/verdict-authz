using Verdict.SharedKernel;

namespace Verdict.Modules.Decision.Contracts;

public interface IDecisionService
{
    Task<DecisionResult> DecideAsync(
        TenantId tenant,
        DecisionRequest request,
        CancellationToken cancellationToken = default);
}
