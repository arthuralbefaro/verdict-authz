using Verdict.Modules.Decision.Contracts;
using Verdict.SharedKernel;

namespace Verdict.Api.Endpoints;

internal static class DecisionEndpoints
{
    public static IEndpointRouteBuilder MapDecisionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/v1/decisions", async (
            DecisionRequest request,
            ITenantContext tenantContext,
            IDecisionService decisionService,
            CancellationToken cancellationToken) =>
        {
            if (!tenantContext.HasTenant)
            {
                return Results.Problem(
                    title: "A valid X-Tenant-Id header is required.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            if (string.IsNullOrWhiteSpace(request.Subject)
                || string.IsNullOrWhiteSpace(request.Action)
                || string.IsNullOrWhiteSpace(request.ResourceType))
            {
                return Results.Problem(
                    title: "subject, action and resourceType are required.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var result = await decisionService.DecideAsync(tenantContext.TenantId, request, cancellationToken);
            return Results.Ok(result);
        });

        return endpoints;
    }
}
