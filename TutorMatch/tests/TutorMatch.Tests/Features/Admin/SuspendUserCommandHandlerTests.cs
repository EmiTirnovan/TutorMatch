using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.Common;
using TutorMatch.Api.Features.Admin.SuspendUser;
using TutorMatch.Api.Features.Admin.UnsuspendUser;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Admin;

public class SuspendUserCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeUserRepository _userRepository = new();
    private readonly FakeRefreshTokenRepository _refreshTokenRepository = new();
    private readonly SuspendUserCommandHandler _suspendHandler;
    private readonly UnsuspendUserCommandHandler _unsuspendHandler;
    private readonly Guid _adminId = Guid.NewGuid();

    public SuspendUserCommandHandlerTests()
    {
        var service = new AccountSuspensionService(_userRepository, _refreshTokenRepository);
        _suspendHandler = new SuspendUserCommandHandler(_userRepository, service, new FakeTimeProvider(Now));
        _unsuspendHandler = new UnsuspendUserCommandHandler(_userRepository, service);
        _userRepository.Add(new User(_adminId, "admin@tutormatch.ro", "hash", "Admin", UserRoles.Admin));
    }

    private User SeedUser(string role = "Student")
    {
        var user = new User(Guid.NewGuid(), $"{Guid.NewGuid():N}@tutormatch.ro", "hash", "User", role);
        _userRepository.Add(user);
        return user;
    }

    [Fact]
    public async Task Given_ExistingStudent_When_Suspending_Then_SuspendsWithReasonAndCurrentTime()
    {
        var user = SeedUser();

        var result = await _suspendHandler.HandleAsync(new SuspendUserCommand(_adminId, user.Id, "Repeated no-shows"));

        result.IsSuccess.Should().BeTrue();
        var stored = _userRepository.GetById(user.Id)!;
        stored.IsSuspended.Should().BeTrue();
        stored.SuspendedReason.Should().Be("Repeated no-shows");
        stored.SuspendedAt.Should().Be(Now.UtcDateTime);
    }

    [Fact]
    public async Task Given_ActiveTokens_When_Suspending_Then_RevokesRefreshTokens()
    {
        var user = SeedUser();
        _refreshTokenRepository.Add(new RefreshToken(Guid.NewGuid(), user.Id, "h", Now.UtcDateTime, Now.UtcDateTime.AddDays(7)));

        await _suspendHandler.HandleAsync(new SuspendUserCommand(_adminId, user.Id, "Reason"));

        _refreshTokenRepository.GetByUserId(user.Id).Should().OnlyContain(t => t.IsRevoked);
    }

    [Fact]
    public async Task Given_AdminTargetsThemselves_When_Suspending_Then_ReturnsValidationError()
    {
        var result = await _suspendHandler.HandleAsync(new SuspendUserCommand(_adminId, _adminId, "Reason"));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Admin.CannotSuspendSelf");
        _userRepository.GetById(_adminId)!.IsSuspended.Should().BeFalse();
    }

    [Fact]
    public async Task Given_AnotherAdmin_When_Suspending_Then_ReturnsValidationError()
    {
        var otherAdmin = SeedUser(UserRoles.Admin);

        var result = await _suspendHandler.HandleAsync(new SuspendUserCommand(_adminId, otherAdmin.Id, "Reason"));

        result.Error.Code.Should().Be("Admin.CannotSuspendAdmin");
        result.Error.Type.Should().Be(ErrorType.Validation);
        otherAdmin.IsSuspended.Should().BeFalse();
    }

    [Fact]
    public async Task Given_UnknownUser_When_Suspending_Then_ReturnsNotFound()
    {
        var result = await _suspendHandler.HandleAsync(new SuspendUserCommand(_adminId, Guid.NewGuid(), "Reason"));

        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Admin.UserNotFound");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_MissingReason_When_Suspending_Then_ReturnsValidationError(string? reason)
    {
        var user = SeedUser();

        var result = await _suspendHandler.HandleAsync(new SuspendUserCommand(_adminId, user.Id, reason));

        result.Error.Type.Should().Be(ErrorType.Validation);
        _userRepository.GetById(user.Id)!.IsSuspended.Should().BeFalse();
    }

    [Fact]
    public async Task Given_AlreadySuspendedUser_When_Suspending_Then_ReturnsConflict()
    {
        var user = SeedUser();
        await _suspendHandler.HandleAsync(new SuspendUserCommand(_adminId, user.Id, "First"));

        var result = await _suspendHandler.HandleAsync(new SuspendUserCommand(_adminId, user.Id, "Second"));

        result.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public async Task Given_SuspendedUser_When_Unsuspending_Then_Succeeds()
    {
        var user = SeedUser();
        await _suspendHandler.HandleAsync(new SuspendUserCommand(_adminId, user.Id, "Reason"));

        var result = await _unsuspendHandler.HandleAsync(new UnsuspendUserCommand(user.Id));

        result.IsSuccess.Should().BeTrue();
        _userRepository.GetById(user.Id)!.IsSuspended.Should().BeFalse();
    }

    [Fact]
    public async Task Given_ActiveUser_When_Unsuspending_Then_ReturnsConflict()
    {
        var user = SeedUser();

        var result = await _unsuspendHandler.HandleAsync(new UnsuspendUserCommand(user.Id));

        result.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public async Task Given_UnknownUser_When_Unsuspending_Then_ReturnsNotFound()
    {
        var result = await _unsuspendHandler.HandleAsync(new UnsuspendUserCommand(Guid.NewGuid()));

        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task Given_NullCommands_When_Handling_Then_ThrowArgumentNullException()
    {
        var suspend = () => _suspendHandler.HandleAsync(null!);
        var unsuspend = () => _unsuspendHandler.HandleAsync(null!);

        await suspend.Should().ThrowAsync<ArgumentNullException>();
        await unsuspend.Should().ThrowAsync<ArgumentNullException>();
    }
}
