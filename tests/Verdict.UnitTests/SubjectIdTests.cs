using Shouldly;
using Verdict.SharedKernel;
using Xunit;

namespace Verdict.UnitTests;

public sealed class SubjectIdTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_rejects_null_or_whitespace(string value)
    {
        Should.Throw<ArgumentException>(() => new SubjectId(value));
    }

    [Fact]
    public void Constructor_round_trips_the_value()
    {
        new SubjectId("user-123").Value.ShouldBe("user-123");
    }

    [Fact]
    public void Equality_is_value_based()
    {
        new SubjectId("user-123").ShouldBe(new SubjectId("user-123"));
    }
}
