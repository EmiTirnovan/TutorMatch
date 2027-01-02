using FluentAssertions;
using TutorMatch.Api.Domain.Users;
using Xunit;

namespace TutorMatch.Tests.Domain.Users;

public class UserSuspensionTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    private static User CreateUser(string role = "Student") =>
        new(Guid.NewGuid(), "user@tutormatch.ro", "hash", "Test User", role);

    [Fact]
    public void Given_NewUser_When_Created_Then_IsNotSuspended()
    {
        var user = CreateUser();

        user.IsSuspended.Should().BeFalse();
        user.SuspendedReason.Should().BeNull();
        user.SuspendedAt.Should().BeNull();
    }

    [Fact]
    public void Given_ActiveUser_When_Suspending_Then_StoresSanitizedReasonAndTimestamp()
    {
        var user = CreateUser();

        user.Suspend("  Repeated no-shows  ", Now);

        user.IsSuspended.Should().BeTrue();
        user.SuspendedReason.Should().Be("Repeated no-shows");
        user.SuspendedAt.Should().Be(Now);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Given_BlankReason_When_Suspending_Then_ThrowsArgumentException(string? reason)
    {
        var user = CreateUser();

        var act = () => user.Suspend(reason!, Now);

        act.Should().Throw<ArgumentException>();
        user.IsSuspended.Should().BeFalse();
    }

    [Fact]
    public void Given_TooLongReason_When_Suspending_Then_ThrowsArgumentException()
    {
        var user = CreateUser();

        var act = () => user.Suspend(new string('a', 501), Now);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_MarkupInReason_When_Suspending_Then_ThrowsArgumentException()
    {
        var user = CreateUser();

        var act = () => user.Suspend("<script>alert(1)</script>", Now);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_AlreadySuspendedUser_When_Suspending_Then_ThrowsInvalidOperationException()
    {
        var user = CreateUser();
        user.Suspend("First reason", Now);

        var act = () => user.Suspend("Second reason", Now.AddHours(1));

        act.Should().Throw<InvalidOperationException>();
        user.SuspendedReason.Should().Be("First reason");
        user.SuspendedAt.Should().Be(Now);
    }

    [Fact]
    public void Given_SuspendedUser_When_Unsuspending_Then_ClearsSuspensionState()
    {
        var user = CreateUser();
        user.Suspend("Reason", Now);

        user.Unsuspend();

        user.IsSuspended.Should().BeFalse();
        user.SuspendedReason.Should().BeNull();
        user.SuspendedAt.Should().BeNull();
    }

    [Fact]
    public void Given_ActiveUser_When_Unsuspending_Then_ThrowsInvalidOperationException()
    {
        var user = CreateUser();

        var act = () => user.Unsuspend();

        act.Should().Throw<InvalidOperationException>();
    }
}
