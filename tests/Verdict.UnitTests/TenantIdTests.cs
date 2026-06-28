using Shouldly;
using Verdict.SharedKernel;
using Xunit;

namespace Verdict.UnitTests;

public sealed class TenantIdTests
{
    [Fact]
    public void New_creates_a_non_empty_id()
    {
        var id = TenantId.New();

        id.Value.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void Constructor_round_trips_the_value()
    {
        var value = Guid.NewGuid();

        var id = new TenantId(value);

        id.Value.ShouldBe(value);
    }

    [Fact]
    public void Constructor_rejects_the_empty_guid()
    {
        Should.Throw<ArgumentException>(() => new TenantId(Guid.Empty));
    }

    [Fact]
    public void Equality_is_value_based()
    {
        var value = Guid.NewGuid();

        new TenantId(value).ShouldBe(new TenantId(value));
    }
}
