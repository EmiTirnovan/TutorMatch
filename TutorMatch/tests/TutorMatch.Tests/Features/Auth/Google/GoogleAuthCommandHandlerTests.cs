using FluentAssertions;
using Microsoft.Extensions.Options;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Auth.Google;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Api.Infrastructure.Tutors;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Auth.Google;

public class GoogleAuthCommandHandlerTests
{
    private readonly FakeUserRepository _userRepository = new();
    private readonly FakeStudentRepository _studentRepository = new();
    private readonly FakeGoogleAuthService _googleAuthService = new();
    private readonly JwtTokenGenerator _jwtTokenGenerator;
    private readonly GoogleAuthCommandHandler _handler;

    public GoogleAuthCommandHandlerTests()
    {
        var jwtOptions = Options.Create(new JwtOptions
        {
            SecretKey = "TestSecretKeyThatIsAtLeast32BytesLongForSecurity!",
            Issuer = "TestIssuer",
            Audience = "TestAudience"
        });
        _jwtTokenGenerator = new JwtTokenGenerator(jwtOptions);
        _handler = new GoogleAuthCommandHandler(_userRepository, _studentRepository, _googleAuthService, _jwtTokenGenerator);
    }

    [Fact]
    public async Task Given_ValidGoogleToken_When_UserDoesNotExist_Then_CreatesUserAndReturnsToken()
    {
        // Arrange
        _googleAuthService.Validator = token => new GoogleUserInfo("google-123", "new.google@tutormatch.ro", "Google Student");
        var command = new GoogleAuthCommand("valid-token", "Student");

        // Act
        var result = await _handler.HandleAsync(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Email.Should().Be("new.google@tutormatch.ro");
        result.Value.FullName.Should().Be("Google Student");
        result.Value.Role.Should().Be("Student");
        result.Value.Token.Should().NotBeNullOrWhiteSpace();

        var userInDb = _userRepository.GetByGoogleId("google-123");
        userInDb.Should().NotBeNull();
        userInDb!.PasswordHash.Should().BeNull(); // No plain text password!
        userInDb.GoogleId.Should().Be("google-123");

        var studentInDb = _studentRepository.GetById(userInDb.Id);
        studentInDb.Should().NotBeNull();
        studentInDb!.Name.Should().Be("Google Student");
    }

    [Fact]
    public async Task Given_ValidGoogleToken_When_UserAlreadyExistsByGoogleId_Then_LogsInSuccessfully()
    {
        // Arrange
        var existingUser = new User(
            Guid.NewGuid(),
            "existing.google@tutormatch.ro",
            null,
            "Existing Google User",
            "Student",
            "google-456");
        _userRepository.Add(existingUser);

        _googleAuthService.Validator = token => new GoogleUserInfo("google-456", "existing.google@tutormatch.ro", "Existing Google User");
        var command = new GoogleAuthCommand("valid-token");

        // Act
        var result = await _handler.HandleAsync(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.UserId.Should().Be(existingUser.Id);
        result.Value.Email.Should().Be(existingUser.Email);
    }

    [Fact]
    public async Task Given_ValidGoogleToken_When_UserExistsByEmailWithoutGoogleId_Then_LinksGoogleAccount()
    {
        // Arrange: User registered originally via email/password
        var existingUser = new User(
            Guid.NewGuid(),
            "email.user@tutormatch.ro",
            "someHash",
            "Email User",
            "Student");
        _userRepository.Add(existingUser);

        _googleAuthService.Validator = token => new GoogleUserInfo("google-789", "email.user@tutormatch.ro", "Email User");
        var command = new GoogleAuthCommand("valid-token");

        // Act
        var result = await _handler.HandleAsync(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.UserId.Should().Be(existingUser.Id);

        var updatedUser = _userRepository.GetById(existingUser.Id);
        updatedUser!.GoogleId.Should().Be("google-789");
    }

    [Fact]
    public async Task Given_InvalidGoogleToken_When_Validating_Then_ReturnsValidationError()
    {
        // Arrange
        _googleAuthService.FailWith = new InvalidOperationException("Signature verification failed");
        var command = new GoogleAuthCommand("invalid-token");

        // Act
        var result = await _handler.HandleAsync(command);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.GoogleTokenInvalid");
    }

    [Fact]
    public async Task Given_EmptyToken_When_Handling_Then_ReturnsValidationError()
    {
        var command = new GoogleAuthCommand("");

        var result = await _handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidGoogleToken");
    }

    [Fact]
    public async Task Given_ValidGoogleTokenWithTutorRole_When_UserDoesNotExist_Then_CreatesUserAndTutorProfile()
    {
        var tutorRepository = new InMemoryTutorRepository();
        var handler = new GoogleAuthCommandHandler(
            _userRepository,
            _studentRepository,
            _googleAuthService,
            _jwtTokenGenerator,
            tutorRepository);
        _googleAuthService.Validator = _ => new GoogleUserInfo("google-tutor-1", "new.tutor@tutormatch.ro", "Google Tutor");

        var result = await handler.HandleAsync(new GoogleAuthCommand("valid-token", "Tutor"));

        result.IsSuccess.Should().BeTrue();
        result.Value!.Role.Should().Be("Tutor");
        var tutor = tutorRepository.GetById(result.Value.UserId);
        tutor.Should().NotBeNull();
        tutor!.Name.Should().Be("Google Tutor");
        tutor.Email.Should().Be("new.tutor@tutormatch.ro");
    }

    [Fact]
    public async Task Given_ExistingTutorUserWithoutProfile_When_AuthenticatingWithGoogle_Then_ProvisionsTutorProfile()
    {
        var tutorRepository = new InMemoryTutorRepository();
        var handler = new GoogleAuthCommandHandler(
            _userRepository,
            _studentRepository,
            _googleAuthService,
            _jwtTokenGenerator,
            tutorRepository);
        var existingTutorUser = new User(
            Guid.NewGuid(),
            "existing.tutor@tutormatch.ro",
            null,
            "Existing Tutor",
            "Tutor",
            "google-tutor-existing");
        _userRepository.Add(existingTutorUser);
        _googleAuthService.Validator = _ => new GoogleUserInfo("google-tutor-existing", "existing.tutor@tutormatch.ro", "Existing Tutor");

        var result = await handler.HandleAsync(new GoogleAuthCommand("valid-token"));

        result.IsSuccess.Should().BeTrue();
        tutorRepository.GetById(existingTutorUser.Id).Should().NotBeNull();
    }

    [Fact]
    public async Task Given_UnverifiedGoogleEmail_When_Handling_Then_ReturnsUnverifiedEmailError()
    {
        _googleAuthService.Validator = _ => new GoogleUserInfo("google-unverified", "unverified@tutormatch.ro", "Unverified", EmailVerified: false);

        var result = await _handler.HandleAsync(new GoogleAuthCommand("valid-token", "Student"));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("Auth.UnverifiedEmail");
    }

    [Fact]
    public async Task Given_InvalidGoogleEmail_When_Handling_Then_ReturnsInvalidTokenError()
    {
        _googleAuthService.Validator = _ => new GoogleUserInfo("google-bad-email", "not-an-email", "Bad Email");

        var result = await _handler.HandleAsync(new GoogleAuthCommand("valid-token", "Student"));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("Auth.InvalidGoogleToken");
    }

    [Fact]
    public async Task Given_DisallowedRole_When_CreatingNewGoogleUser_Then_ReturnsInvalidRoleError()
    {
        _googleAuthService.Validator = _ => new GoogleUserInfo("google-admin", "admin@tutormatch.ro", "Admin Attempt");

        var result = await _handler.HandleAsync(new GoogleAuthCommand("valid-token", "Admin"));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("Auth.InvalidRole");
        _userRepository.GetByGoogleId("google-admin").Should().BeNull();
    }

    [Fact]
    public async Task Given_BlankNameInGooglePayload_When_CreatingUser_Then_FallsBackToEmailPrefix()
    {
        _googleAuthService.Validator = _ => new GoogleUserInfo("google-noname", "ana.pop@tutormatch.ro", "   ");

        var result = await _handler.HandleAsync(new GoogleAuthCommand("valid-token", "Student"));

        result.IsSuccess.Should().BeTrue();
        result.Value!.FullName.Should().Be("ana.pop");
    }

    [Fact]
    public async Task Given_RefreshTokenServiceConfigured_When_AuthenticatingWithGoogle_Then_ReturnsAndPersistsRefreshToken()
    {
        var refreshRepo = new FakeRefreshTokenRepository();
        var refreshGenerator = new RefreshTokenGenerator();
        var refreshService = new RefreshTokenService(refreshRepo, refreshGenerator, Options.Create(new JwtOptions()));
        var handler = new GoogleAuthCommandHandler(
            _userRepository,
            _studentRepository,
            _googleAuthService,
            _jwtTokenGenerator,
            refreshTokenService: refreshService);
        _googleAuthService.Validator = _ => new GoogleUserInfo("google-rt-1", "rt.google@tutormatch.ro", "Google RT");

        var result = await handler.HandleAsync(new GoogleAuthCommand("valid-token", "Student"));

        result.IsSuccess.Should().BeTrue();
        result.Value.RefreshToken.Should().NotBeNullOrWhiteSpace();
        refreshRepo.GetByTokenHash(refreshGenerator.HashToken(result.Value.RefreshToken)).Should().NotBeNull();
    }
}
