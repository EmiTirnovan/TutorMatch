using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Auth.Login;

public class LoginCommandHandler : ICommandHandler<LoginCommand, Result<AuthResponse>>
{
    private const string InvalidCredentialsCode = "Auth.InvalidCredentials";
    private const string InvalidCredentialsMessage = "Invalid email or password.";

    // Pre-computed valid BCrypt (cost 11) hash used to equalize verification time when the account
    // does not exist or has no local password (e.g. Google-only accounts), mitigating timing enumeration.
    public const string DummyPasswordHash = "$2a$11$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy";

    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly ITutorRepository? _tutorRepository;
    private readonly IRefreshTokenService? _refreshTokenService;

    public LoginCommandHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator jwtTokenGenerator,
        ITutorRepository? tutorRepository = null,
        IRefreshTokenService? refreshTokenService = null)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _jwtTokenGenerator = jwtTokenGenerator;
        _tutorRepository = tutorRepository;
        _refreshTokenService = refreshTokenService;
    }

    public Task<Result<AuthResponse>> HandleAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (string.IsNullOrWhiteSpace(command.Email) || string.IsNullOrWhiteSpace(command.Password))
        {
            return Task.FromResult(Result<AuthResponse>.Failure(
                Error.Validation(InvalidCredentialsCode, InvalidCredentialsMessage)));
        }

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();
        var user = _userRepository.GetByEmail(normalizedEmail);
        var hasUsablePassword = user is not null && !string.IsNullOrEmpty(user.PasswordHash);
        var hashToVerify = hasUsablePassword ? user!.PasswordHash! : DummyPasswordHash;

        var isValidPassword = _passwordHasher.VerifyPassword(command.Password, hashToVerify);
        if (!hasUsablePassword || !isValidPassword)
        {
            return Task.FromResult(Result<AuthResponse>.Failure(
                Error.Validation(InvalidCredentialsCode, InvalidCredentialsMessage)));
        }

        // Checked only after the password is verified so that suspension status is not disclosed to anonymous callers.
        if (user!.IsSuspended)
        {
            return Task.FromResult(Result<AuthResponse>.Failure(AuthErrors.AccountSuspended()));
        }

        if (user.Role.Equals("Tutor", StringComparison.OrdinalIgnoreCase))
        {
            if (_tutorRepository is not null && _tutorRepository.GetById(user.Id) is null)
            {
                _tutorRepository.Add(new Tutor(user.FullName, user.Email, "Tutor on TutorMatch", 50m, user.Id));
            }
        }

        var token = _jwtTokenGenerator.GenerateToken(user);
        var refreshToken = _refreshTokenService?.IssueToken(user.Id).Token ?? string.Empty;
        var response = new AuthResponse(token, user.Id, user.Email, user.FullName, user.Role, refreshToken);

        return Task.FromResult(Result<AuthResponse>.Success(response));
    }
}
