using Verdict.Modules.AccessModel.Contracts;
using Verdict.SharedKernel;

namespace Verdict.Api.Endpoints;

internal static class AssignmentEndpoints
{
    public static IEndpointRouteBuilder MapAssignmentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapDelete("/v1/subjects/{subjectId}/roles/{roleId:guid}", async (
            string subjectId,
            Guid roleId,
            ITenantContext tenantContext,
            IAssignmentRevoker revoker,
            CancellationToken cancellationToken) =>
        {
            if (!tenantContext.HasTenant)
            {
                return Results.Problem(
                    title: "A valid X-Tenant-Id header is required.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            if (string.IsNullOrWhiteSpace(subjectId) || roleId == Guid.Empty)
            {
                return Results.Problem(
                    title: "subjectId and roleId are required.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            await revoker.RevokeAsync(tenantContext.TenantId, new SubjectId(subjectId), roleId, cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }
}
