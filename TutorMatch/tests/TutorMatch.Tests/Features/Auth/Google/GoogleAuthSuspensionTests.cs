using FluentAssertions;
using Microsoft.Extensions.Options;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Auth;
using TutorMatch.Api.Features.Auth.Google;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Auth.Google;

public class GoogleAuthSuspensionTests
{
    private readonly FakeUserRepository _userRepository = new();
    private readonly FakeStudentRepository _studentRepository = new();
    private readonly FakeGoogleAuthService _googleAuthService = new();
    private readonly GoogleAuthCommandHandler _handler;

    public GoogleAuthSuspensionTests()
    {
        var jwtOptions = Options.Create(new JwtOptions
        {
            SecretKey = "TestSecretKeyThatIsAtLeast32BytesLongForSecurity!",
            Issuer = "TestIssuer",
            Audience = "TestAudience"
        });
        _handler = new GoogleAuthCommandHandler(
            _userRepository, _studentRepository, _googleAuthService, new JwtTokenGenerator(jwtOptions));
    }

    [Fact]
    public async Task Given_SuspendedUserLinkedToGoogle_When_SigningInWithGoogle_Then_ReturnsForbidden()
    {
        var user = new User(Guid.NewGuid(), "g@tutormatch.ro", null, "Google User", "Student", "google-1");
        user.Suspend("Abuse", DateTime.UtcNow);
        _userRepository.Add(user);
        _googleAuthService.Validator = _ => new GoogleUserInfo("google-1", "g@tutormatch.ro", "Google User");

        var result = await _handler.HandleAsync(new GoogleAuthCommand("token"));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(AuthErrors.AccountSuspendedCode);
    }

    [Fact]
    public async Task Given_SuspendedPasswordUserWithSameEmail_When_SigningInWithGoogle_Then_ReturnsForbiddenAndDoesNotLinkGoogleId()
    {
        var user = new User(Guid.NewGuid(), "g@tutormatch.ro", "hash", "Password User", "Student");
        user.Suspend("Abuse", DateTime.UtcNow);
        _userRepository.Add(user);
        _googleAuthService.Validator = _ => new GoogleUserInfo("google-2", "g@tutormatch.ro", "Someone");

        var result = await _handler.HandleAsync(new GoogleAuthCommand("token"));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        _userRepository.GetById(user.Id)!.GoogleId.Should().BeNull();
    }

    [Fact]
    public async Task Given_ActiveUserLinkedToGoogle_When_SigningInWithGoogle_Then_Succeeds()
    {
        var user = new User(Guid.NewGuid(), "g@tutormatch.ro", null, "Google User", "Student", "google-3");
        _userRepository.Add(user);
        _googleAuthService.Validator = _ => new GoogleUserInfo("google-3", "g@tutormatch.ro", "Google User");

        var result = await _handler.HandleAsync(new GoogleAuthCommand("token"));

        result.IsSuccess.Should().BeTrue();
    }
}
