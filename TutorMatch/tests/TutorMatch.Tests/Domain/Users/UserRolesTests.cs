using FluentAssertions;
using TutorMatch.Api.Domain.Users;
using Xunit;

namespace TutorMatch.Tests.Domain.Users;

public class UserRolesTests
{
    [Theory]
    [InlineData("Admin")]
    [InlineData("admin")]
    [InlineData("ADMIN")]
    [InlineData("  Admin  ")]
    public void Given_AdminRoleInAnyCasing_When_CheckingIsAdmin_Then_ReturnsTrue(string role)
    {
        UserRoles.IsAdmin(role).Should().BeTrue();
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Tutor")]
    [InlineData("Administrator")]
    [InlineData("")]
    [InlineData(null)]
    public void Given_NonAdminRole_When_CheckingIsAdmin_Then_ReturnsFalse(string? role)
    {
        UserRoles.IsAdmin(role).Should().BeFalse();
    }
}
