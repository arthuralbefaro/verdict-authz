namespace Verdict.SharedKernel;

public interface IReadinessProbe
{
    string Name { get; }

    ValueTask<bool> IsReadyAsync(CancellationToken cancellationToken);
}
