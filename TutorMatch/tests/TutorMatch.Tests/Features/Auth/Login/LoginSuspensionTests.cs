using FluentAssertions;
using Microsoft.Extensions.Options;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Auth;
using TutorMatch.Api.Features.Auth.Login;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Auth.Login;

public class LoginSuspensionTests
{
    private const string Password = "CorrectPassword123!";

    private readonly FakeUserRepository _userRepository = new();
    private readonly BCryptPasswordHasher _passwordHasher = new();
    private readonly LoginCommandHandler _handler;

    public LoginSuspensionTests()
    {
        var jwtOptions = Options.Create(new JwtOptions
        {
            SecretKey = "TestSecretKeyThatIsAtLeast32BytesLongForSecurity!",
            Issuer = "TestIssuer",
            Audience = "TestAudience"
        });
        _handler = new LoginCommandHandler(_userRepository, _passwordHasher, new JwtTokenGenerator(jwtOptions));
    }

    private User SeedUser(bool suspended)
    {
        var user = new User(Guid.NewGuid(), "user@tutormatch.ro", _passwordHasher.HashPassword(Password), "Alex Test", "Student");
        if (suspended)
        {
            user.Suspend("Violated community rules", DateTime.UtcNow);
        }

        _userRepository.Add(user);
        return user;
    }

    [Fact]
    public async Task Given_SuspendedUserWithCorrectPassword_When_LoggingIn_Then_ReturnsForbiddenWithClearMessage()
    {
        SeedUser(suspended: true);

        var result = await _handler.HandleAsync(new LoginCommand("user@tutormatch.ro", Password));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(AuthErrors.AccountSuspendedCode);
        result.Error.Description.Should().Contain("suspended");
    }

    [Fact]
    public async Task Given_SuspendedUserWithWrongPassword_When_LoggingIn_Then_DoesNotDiscloseSuspension()
    {
        SeedUser(suspended: true);

        var result = await _handler.HandleAsync(new LoginCommand("user@tutormatch.ro", "WrongPassword!"));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
    }

    [Fact]
    public async Task Given_UnsuspendedUser_When_LoggingIn_Then_Succeeds()
    {
        var user = SeedUser(suspended: true);
        user.Unsuspend();

        var result = await _handler.HandleAsync(new LoginCommand("user@tutormatch.ro", Password));

        result.IsSuccess.Should().BeTrue();
    }
}
