using FluentAssertions;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.GetUsers;
using Xunit;

namespace TutorMatch.Tests.Features.Admin;

public class GetAdminUsersQueryHandlerTests : AdminQueryTestBase
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    private readonly GetAdminUsersQueryHandler _handler;

    public GetAdminUsersQueryHandlerTests()
    {
        _handler = new GetAdminUsersQueryHandler(Context);
    }

    private async Task SeedAsync()
    {
        var alice = new User(Guid.NewGuid(), "alice@tutormatch.ro", "h", "Alice Popescu", UserRoles.Student, createdAt: Now.AddDays(-5));
        var bob = new User(Guid.NewGuid(), "bob@tutormatch.ro", "h", "Bob Ionescu", UserRoles.Tutor, createdAt: Now.AddDays(-4));
        var carol = new User(Guid.NewGuid(), "carol@example.com", "h", "Carol 100% Pure", UserRoles.Tutor, createdAt: Now.AddDays(-3));
        var dave = new User(Guid.NewGuid(), "dave_admin@tutormatch.ro", "h", "Dave Admin", UserRoles.Admin, createdAt: Now.AddDays(-2));
        bob.Suspend("Spam", Now);
        Context.Users.AddRange(alice, bob, carol, dave);
        await Context.SaveChangesAsync();
    }

    private static GetAdminUsersQuery Query(
        string? search = null, string? role = null, string? status = null, int page = 1, int pageSize = 20) =>
        new(search, role, status, page, pageSize);

    [Fact]
    public async Task Given_NoFilters_When_ListingUsers_Then_ReturnsAllNewestFirstWithModerationFields()
    {
        await SeedAsync();

        var result = await _handler.HandleAsync(Query());

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(4);
        result.Value.Users.Select(u => u.FullName)
            .Should().ContainInOrder("Dave Admin", "Carol 100% Pure", "Bob Ionescu", "Alice Popescu");
        var bob = result.Value.Users.Single(u => u.Email == "bob@tutormatch.ro");
        bob.IsSuspended.Should().BeTrue();
        bob.SuspendedReason.Should().Be("Spam");
    }

    [Theory]
    [InlineData("ALICE", "alice@tutormatch.ro")]
    [InlineData("ionescu", "bob@tutormatch.ro")]
    [InlineData("example.com", "carol@example.com")]
    [InlineData("  alice  ", "alice@tutormatch.ro")]
    public async Task Given_SearchTerm_When_ListingUsers_Then_MatchesNameOrEmailCaseInsensitively(string search, string expectedEmail)
    {
        await SeedAsync();

        var result = await _handler.HandleAsync(Query(search: search));

        result.Value.Users.Should().ContainSingle().Which.Email.Should().Be(expectedEmail);
    }

    [Fact]
    public async Task Given_PercentInSearch_When_ListingUsers_Then_TreatsItAsLiteralNotWildcard()
    {
        await SeedAsync();

        var percent = await _handler.HandleAsync(Query(search: "100%"));
        var lone = await _handler.HandleAsync(Query(search: "%"));

        percent.Value.Users.Should().ContainSingle().Which.FullName.Should().Be("Carol 100% Pure");
        lone.Value.Users.Should().ContainSingle().Which.FullName.Should().Be("Carol 100% Pure");
    }

    [Fact]
    public async Task Given_UnderscoreInSearch_When_ListingUsers_Then_TreatsItAsLiteral()
    {
        await SeedAsync();

        var result = await _handler.HandleAsync(Query(search: "dave_admin"));
        var wildcardMisuse = await _handler.HandleAsync(Query(search: "dave-admin"));

        result.Value.Users.Should().ContainSingle();
        wildcardMisuse.Value.Users.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Student", 1)]
    [InlineData("tutor", 2)]
    [InlineData("Admin", 1)]
    [InlineData("All", 4)]
    [InlineData(null, 4)]
    [InlineData("", 4)]
    public async Task Given_RoleFilter_When_ListingUsers_Then_ReturnsOnlyThatRole(string? role, int expected)
    {
        await SeedAsync();

        var result = await _handler.HandleAsync(Query(role: role));

        result.Value.TotalCount.Should().Be(expected);
    }

    [Theory]
    [InlineData("Active", 3)]
    [InlineData("suspended", 1)]
    [InlineData("All", 4)]
    [InlineData(null, 4)]
    public async Task Given_StatusFilter_When_ListingUsers_Then_ReturnsOnlyThatStatus(string? status, int expected)
    {
        await SeedAsync();

        var result = await _handler.HandleAsync(Query(status: status));

        result.Value.TotalCount.Should().Be(expected);
    }

    [Fact]
    public async Task Given_CombinedFilters_When_ListingUsers_Then_AppliesAllOfThem()
    {
        await SeedAsync();

        var result = await _handler.HandleAsync(Query(search: "bob", role: "Tutor", status: "Suspended"));

        result.Value.Users.Should().ContainSingle().Which.Email.Should().Be("bob@tutormatch.ro");
    }

    [Fact]
    public async Task Given_Pagination_When_ListingUsers_Then_ReturnsRequestedPageAndFullTotal()
    {
        await SeedAsync();

        var second = await _handler.HandleAsync(Query(page: 2, pageSize: 3));
        var beyond = await _handler.HandleAsync(Query(page: 5, pageSize: 3));

        second.Value.Users.Should().ContainSingle().Which.FullName.Should().Be("Alice Popescu");
        second.Value.TotalCount.Should().Be(4);
        second.Value.Page.Should().Be(2);
        second.Value.PageSize.Should().Be(3);
        beyond.Value.Users.Should().BeEmpty();
        beyond.Value.TotalCount.Should().Be(4);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task Given_InvalidPaging_When_ListingUsers_Then_ReturnsValidationError(int page, int pageSize)
    {
        var result = await _handler.HandleAsync(Query(page: page, pageSize: pageSize));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Admin.InvalidUserFilter");
    }

    [Fact]
    public async Task Given_MaxPageSize_When_ListingUsers_Then_IsAccepted()
    {
        var result = await _handler.HandleAsync(Query(pageSize: GetAdminUsersQueryHandler.MaxPageSize));

        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("role", "Superuser")]
    [InlineData("status", "Banned")]
    public async Task Given_UnknownFilterValue_When_ListingUsers_Then_ReturnsValidationError(string field, string value)
    {
        var query = field == "role" ? Query(role: value) : Query(status: value);

        var result = await _handler.HandleAsync(query);

        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task Given_TooLongSearch_When_ListingUsers_Then_ReturnsValidationError()
    {
        var result = await _handler.HandleAsync(Query(search: new string('a', GetAdminUsersQueryHandler.MaxSearchLength + 1)));

        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task Given_NullQuery_When_ListingUsers_Then_ThrowsArgumentNullException()
    {
        var act = () => _handler.HandleAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
