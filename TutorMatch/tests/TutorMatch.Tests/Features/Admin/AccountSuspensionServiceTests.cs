using FluentAssertions;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.Common;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Admin;

public class AccountSuspensionServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    private readonly FakeUserRepository _userRepository = new();
    private readonly FakeRefreshTokenRepository _refreshTokenRepository = new();
    private readonly AccountSuspensionService _service;

    public AccountSuspensionServiceTests()
    {
        _service = new AccountSuspensionService(_userRepository, _refreshTokenRepository);
    }

    private User SeedUser()
    {
        var user = new User(Guid.NewGuid(), "u@tutormatch.ro", "hash", "User", "Student");
        _userRepository.Add(user);
        return user;
    }

    [Fact]
    public void Given_ActiveUserWithTokens_When_Suspending_Then_PersistsSuspensionAndRevokesAllTokens()
    {
        var user = SeedUser();
        _refreshTokenRepository.Add(new RefreshToken(Guid.NewGuid(), user.Id, "hash-1", Now, Now.AddDays(7)));
        _refreshTokenRepository.Add(new RefreshToken(Guid.NewGuid(), user.Id, "hash-2", Now, Now.AddDays(7)));

        var result = _service.Suspend(user, "Abusive behavior", Now);

        result.IsSuccess.Should().BeTrue();
        var stored = _userRepository.GetById(user.Id)!;
        stored.IsSuspended.Should().BeTrue();
        stored.SuspendedReason.Should().Be("Abusive behavior");
        stored.SuspendedAt.Should().Be(Now);
        _refreshTokenRepository.GetByUserId(user.Id).Should().OnlyContain(t => t.IsRevoked);
    }

    [Fact]
    public void Given_BlankReason_When_Suspending_Then_ReturnsValidationErrorAndRevokesNothing()
    {
        var user = SeedUser();
        _refreshTokenRepository.Add(new RefreshToken(Guid.NewGuid(), user.Id, "hash-1", Now, Now.AddDays(7)));

        var result = _service.Suspend(user, "  ", Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        user.IsSuspended.Should().BeFalse();
        _refreshTokenRepository.GetByUserId(user.Id).Should().OnlyContain(t => !t.IsRevoked);
    }

    [Fact]
    public void Given_AlreadySuspendedUser_When_Suspending_Then_ReturnsConflict()
    {
        var user = SeedUser();
        _service.Suspend(user, "First", Now);

        var result = _service.Suspend(user, "Second", Now.AddHours(1));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Admin.UserAlreadySuspended");
    }

    [Fact]
    public void Given_SuspendedUser_When_Unsuspending_Then_ClearsSuspensionAndPersists()
    {
        var user = SeedUser();
        _service.Suspend(user, "Reason", Now);

        var result = _service.Unsuspend(user);

        result.IsSuccess.Should().BeTrue();
        _userRepository.GetById(user.Id)!.IsSuspended.Should().BeFalse();
    }

    [Fact]
    public void Given_ActiveUser_When_Unsuspending_Then_ReturnsConflict()
    {
        var user = SeedUser();

        var result = _service.Unsuspend(user);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Admin.UserNotSuspended");
    }

    [Fact]
    public void Given_NullUser_When_SuspendingOrUnsuspending_Then_ThrowsArgumentNullException()
    {
        var suspend = () => _service.Suspend(null!, "Reason", Now);
        var unsuspend = () => _service.Unsuspend(null!);

        suspend.Should().Throw<ArgumentNullException>();
        unsuspend.Should().Throw<ArgumentNullException>();
    }
}
