using FluentAssertions;
using Microsoft.AspNetCore.Http;
using TutorMatch.Api.Common.Results;
using Xunit;

namespace TutorMatch.Tests.Common.Results;

public class ForbiddenResultTests
{
    [Fact]
    public void Given_ForbiddenFactory_When_CreatingError_Then_ReturnsExpectedProperties()
    {
        var error = Error.Forbidden("Auth.Forbidden", "Not allowed");

        error.Code.Should().Be("Auth.Forbidden");
        error.Description.Should().Be("Not allowed");
        error.Type.Should().Be(ErrorType.Forbidden);
        ((int)ErrorType.Forbidden).Should().Be(403);
    }

    [Fact]
    public void Given_ForbiddenFailure_When_ConvertingToHttpResult_Then_Returns403()
    {
        var result = Result.Failure(Error.Forbidden("Auth.Forbidden", "Not allowed"));

        var httpResult = result.ToHttpResult();

        httpResult.Should().BeAssignableTo<IStatusCodeHttpResult>()
            .Which.StatusCode.Should().Be(403);
    }

    [Fact]
    public void Given_ForbiddenValueFailure_When_ConvertingToHttpResult_Then_Returns403()
    {
        var result = Result<string>.Failure(Error.Forbidden("Auth.Forbidden", "Not allowed"));

        var httpResult = result.ToHttpResult();

        httpResult.Should().BeAssignableTo<IStatusCodeHttpResult>()
            .Which.StatusCode.Should().Be(403);
    }
}
