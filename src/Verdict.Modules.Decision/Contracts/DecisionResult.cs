namespace Verdict.Modules.Decision.Contracts;

public sealed record DecisionResult(bool Allowed, DecisionReason Reason, Guid DecisionId, DateTimeOffset DecidedAt);
