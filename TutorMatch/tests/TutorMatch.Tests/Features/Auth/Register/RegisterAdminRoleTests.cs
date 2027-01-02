using FluentAssertions;
using Microsoft.Extensions.Options;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.Auth.Register;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Auth.Register;

public class RegisterAdminRoleTests
{
    private readonly FakeUserRepository _userRepository = new();
    private readonly RegisterCommandHandler _handler;

    public RegisterAdminRoleTests()
    {
        var jwtOptions = Options.Create(new JwtOptions
        {
            SecretKey = "TestSecretKeyThatIsAtLeast32BytesLongForSecurity!",
            Issuer = "TestIssuer",
            Audience = "TestAudience"
        });
        _handler = new RegisterCommandHandler(
            _userRepository,
            new FakeStudentRepository(),
            new BCryptPasswordHasher(),
            new JwtTokenGenerator(jwtOptions));
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("admin")]
    [InlineData("ADMIN")]
    [InlineData("  Admin  ")]
    public async Task Given_AdminRole_When_Registering_Then_ReturnsInvalidRoleAndCreatesNoUser(string role)
    {
        var result = await _handler.HandleAsync(
            new RegisterCommand("evil@tutormatch.ro", "Password123!", "Evil User", role));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidRole");
        _userRepository.GetByEmail("evil@tutormatch.ro").Should().BeNull();
    }
}
