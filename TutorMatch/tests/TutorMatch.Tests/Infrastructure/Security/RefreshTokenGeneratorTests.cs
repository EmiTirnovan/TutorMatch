using FluentAssertions;
using TutorMatch.Api.Infrastructure.Security;
using Xunit;

namespace TutorMatch.Tests.Infrastructure.Security;

public class RefreshTokenGeneratorTests
{
    private readonly RefreshTokenGenerator _generator = new();

    [Fact]
    public void Given_Generator_When_GeneratingTokens_Then_ReturnsUniqueUrlSafeHighEntropyTokens()
    {
        var token1 = _generator.GenerateToken();
        var token2 = _generator.GenerateToken();

        token1.Should().NotBeNullOrWhiteSpace();
        token2.Should().NotBeNullOrWhiteSpace();
        token1.Should().NotBe(token2);
        token1.Length.Should().BeGreaterThanOrEqualTo(64);
        token1.Should().NotContain("+").And.NotContain("/").And.NotContain("=");
    }

    [Fact]
    public void Given_Token_When_Hashing_Then_ReturnsDeterministicLowercaseSha256Hex()
    {
        var rawToken = _generator.GenerateToken();

        var hash1 = _generator.HashToken(rawToken);
        var hash2 = _generator.HashToken(rawToken);

        hash1.Should().Be(hash2);
        hash1.Should().NotBe(rawToken);
        hash1.Should().HaveLength(64);
        hash1.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_BlankToken_When_Hashing_Then_ThrowsArgumentException(string token)
    {
        var act = () => _generator.HashToken(token);

        act.Should().Throw<ArgumentException>().WithParameterName("token");
    }
}
