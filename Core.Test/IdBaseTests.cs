using Calcusystem.Core.Identity;
using FluentAssertions;
using Xunit;

namespace Calcusystem.Core.Test;

public class IdBaseTests
{
    private sealed class Thing(string id) : IdBase(id);

    [Fact]
    public void TheSentinelMintsAFreshIdEachTime()
    {
        var first = new Thing(IdBase.CREATE_NEW_ID);
        var second = new Thing(IdBase.CREATE_NEW_ID);

        Guid.TryParse(first.Id, out _).Should().BeTrue();
        first.Id.Should().NotBe(second.Id);
    }

    /* A saved graph refers to its nodes by id, so an id changed on the way in would break every reference to it. */
    [Fact]
    public void AnyOtherIdIsKeptAsGiven()
    {
        new Thing(" node-1 ").Id.Should().Be(" node-1 ");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ABlankIdIsRefused(string? id)
    {
        var creating = () => new Thing(id!);

        creating.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void EqualityAndHashingAreById()
    {
        new Thing("a").Should().Be(new Thing("a"));
        new Thing("a").GetHashCode().Should().Be(new Thing("a").GetHashCode());
        new Thing("a").Should().NotBe(new Thing("b"));
    }
}
