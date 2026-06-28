namespace Verdict.Modules.Decision.Contracts;

public sealed record DecisionRequest(string Subject, string Action, string ResourceType, string? ResourceId = null);
