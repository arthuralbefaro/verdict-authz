using Verdict.Modules.Decision.Contracts;

namespace Verdict.Modules.Decision.Domain;

internal readonly record struct DecisionOutcome(bool Allowed, DecisionReason Reason);
