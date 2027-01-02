using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Students;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Auth.Google;

public class GoogleAuthCommandHandler : ICommandHandler<GoogleAuthCommand, Result<AuthResponse>>
{
    private const string DefaultTutorBio = "Tutor on TutorMatch";
    private const decimal DefaultTutorHourlyRate = 50m;

    private readonly IUserRepository _userRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly ITutorRepository? _tutorRepository;
    private readonly IGoogleAuthService _googleAuthService;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly IRefreshTokenService? _refreshTokenService;

    public GoogleAuthCommandHandler(
        IUserRepository userRepository,
        IStudentRepository studentRepository,
        IGoogleAuthService googleAuthService,
        IJwtTokenGenerator jwtTokenGenerator,
        ITutorRepository? tutorRepository = null,
        IRefreshTokenService? refreshTokenService = null)
    {
        _userRepository = userRepository;
        _studentRepository = studentRepository;
        _googleAuthService = googleAuthService;
        _jwtTokenGenerator = jwtTokenGenerator;
        _tutorRepository = tutorRepository;
        _refreshTokenService = refreshTokenService;
    }

    public async Task<Result<AuthResponse>> HandleAsync(GoogleAuthCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var googleUserResult = await ValidateGoogleTokenAsync(command.Token, cancellationToken);
        if (googleUserResult.IsFailure)
        {
            return Result<AuthResponse>.Failure(googleUserResult.Error!);
        }

        var googleUser = googleUserResult.Value!;
        var normalizedEmail = googleUser.Email.Trim().ToLowerInvariant();
        var userResult = ResolveOrCreateUser(googleUser, normalizedEmail, command.Role);
        if (userResult.IsFailure)
        {
            return Result<AuthResponse>.Failure(userResult.Error!);
        }

        var (user, isNewUser) = userResult.Value;
        if (user.IsSuspended)
        {
            return Result<AuthResponse>.Failure(AuthErrors.AccountSuspended());
        }

        EnsureDomainProfile(user, isNewUser);

        return Result<AuthResponse>.Success(CreateAuthResponse(user));
    }

    private async Task<Result<GoogleUserInfo>> ValidateGoogleTokenAsync(string? token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return Result<GoogleUserInfo>.Failure(
                Error.Validation("Auth.InvalidGoogleToken", "Google ID token cannot be empty."));
        }

        GoogleUserInfo googleUser;
        try
        {
            googleUser = await _googleAuthService.ValidateTokenAsync(token, cancellationToken);
        }
        catch (Exception)
        {
            return Result<GoogleUserInfo>.Failure(
                Error.Validation("Auth.GoogleTokenInvalid", "Google token validation failed."));
        }

        if (!googleUser.EmailVerified)
        {
            return Result<GoogleUserInfo>.Failure(
                Error.Validation("Auth.UnverifiedEmail", "Google account email must be verified."));
        }

        if (string.IsNullOrWhiteSpace(googleUser.Email) || !googleUser.Email.Contains('@'))
        {
            return Result<GoogleUserInfo>.Failure(
                Error.Validation("Auth.InvalidGoogleToken", "Google token does not contain a valid email address."));
        }

        return Result<GoogleUserInfo>.Success(googleUser);
    }

    private Result<(User User, bool IsNewUser)> ResolveOrCreateUser(
        GoogleUserInfo googleUser,
        string normalizedEmail,
        string? requestedRole)
    {
        var existingUser = FindOrLinkExistingUser(googleUser, normalizedEmail);
        if (existingUser is not null)
        {
            return Result<(User, bool)>.Success((existingUser, false));
        }

        return CreateNewUser(googleUser, normalizedEmail, requestedRole);
    }

    private User? FindOrLinkExistingUser(GoogleUserInfo googleUser, string normalizedEmail)
    {
        var user = _userRepository.GetByGoogleId(googleUser.GoogleId);
        if (user is not null)
        {
            return user;
        }

        user = _userRepository.GetByEmail(normalizedEmail);
        if (user is null)
        {
            return null;
        }

        // A suspended account is rejected by the caller; do not link a new Google identity to it.
        if (user.IsSuspended)
        {
            return user;
        }

        user.SetGoogleId(googleUser.GoogleId);
        _userRepository.Update(user);
        return user;
    }

    private Result<(User User, bool IsNewUser)> CreateNewUser(
        GoogleUserInfo googleUser,
        string normalizedEmail,
        string? requestedRole)
    {
        var roleResult = ResolveRole(requestedRole);
        if (roleResult.IsFailure)
        {
            return Result<(User, bool)>.Failure(roleResult.Error!);
        }

        var fullName = string.IsNullOrWhiteSpace(googleUser.Name)
            ? normalizedEmail.Split('@')[0]
            : googleUser.Name.Trim();

        var user = new User(
            Guid.NewGuid(),
            normalizedEmail,
            passwordHash: null,
            fullName: fullName,
            role: roleResult.Value!,
            googleId: googleUser.GoogleId);

        _userRepository.Add(user);
        return Result<(User, bool)>.Success((user, true));
    }

    private static Result<string> ResolveRole(string? requestedRole)
    {
        var rawRole = string.IsNullOrWhiteSpace(requestedRole) ? "Student" : requestedRole.Trim();

        if (rawRole.Equals("Student", StringComparison.OrdinalIgnoreCase))
        {
            return Result<string>.Success("Student");
        }

        if (rawRole.Equals("Tutor", StringComparison.OrdinalIgnoreCase))
        {
            return Result<string>.Success("Tutor");
        }

        return Result<string>.Failure(
            Error.Validation("Auth.InvalidRole", "Role must be either 'Student' or 'Tutor'."));
    }

    private void EnsureDomainProfile(User user, bool isNewUser)
    {
        if (user.Role.Equals("Tutor", StringComparison.OrdinalIgnoreCase))
        {
            EnsureTutorProfile(user);
            return;
        }

        if (isNewUser && user.Role.Equals("Student", StringComparison.OrdinalIgnoreCase))
        {
            EnsureStudentProfile(user);
        }
    }

    private void EnsureStudentProfile(User user)
    {
        if (_studentRepository.GetById(user.Id) is null)
        {
            _studentRepository.Add(new Student(user.Id, user.FullName, user.Email));
        }
    }

    private void EnsureTutorProfile(User user)
    {
        if (_tutorRepository is not null && _tutorRepository.GetById(user.Id) is null)
        {
            _tutorRepository.Add(new Tutor(user.FullName, user.Email, DefaultTutorBio, DefaultTutorHourlyRate, user.Id));
        }
    }

    private AuthResponse CreateAuthResponse(User user)
    {
        var token = _jwtTokenGenerator.GenerateToken(user);
        var refreshToken = _refreshTokenService?.IssueToken(user.Id).Token ?? string.Empty;
        return new AuthResponse(token, user.Id, user.Email, user.FullName, user.Role, refreshToken);
    }
}
