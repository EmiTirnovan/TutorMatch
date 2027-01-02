using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.Common;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Api.Features.Admin.GetUsers;

public class GetAdminUsersQueryHandler : IQueryHandler<GetAdminUsersQuery, Result<GetAdminUsersResponse>>
{
    public const int MaxPageSize = 100;
    public const int MaxSearchLength = 200;

    private const char LikeEscape = '\\';

    private readonly TutorMatchDbContext _dbContext;

    public GetAdminUsersQueryHandler(TutorMatchDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<GetAdminUsersResponse>> HandleAsync(
        GetAdminUsersQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 1)
        {
            return Fail("Page must be at least 1.");
        }

        if (query.PageSize < 1 || query.PageSize > MaxPageSize)
        {
            return Fail($"PageSize must be between 1 and {MaxPageSize}.");
        }

        var search = query.Search?.Trim();
        if (search is { Length: > MaxSearchLength })
        {
            return Fail($"Search cannot exceed {MaxSearchLength} characters.");
        }

        if (!TryParseRole(query.Role, out var role))
        {
            return Fail("Role must be one of: All, Student, Tutor, Admin.");
        }

        if (!TryParseStatus(query.Status, out var suspendedFilter))
        {
            return Fail("Status must be one of: All, Active, Suspended.");
        }

        var users = _dbContext.Users.AsNoTracking();

        if (!string.IsNullOrEmpty(search))
        {
            var pattern = $"%{EscapeLike(search)}%";
            users = users.Where(u =>
                EF.Functions.Like(u.FullName, pattern, "\\") ||
                EF.Functions.Like(u.Email, pattern, "\\"));
        }

        if (role is not null)
        {
            users = users.Where(u => u.Role == role);
        }

        if (suspendedFilter.HasValue)
        {
            users = users.Where(u => u.IsSuspended == suspendedFilter.Value);
        }

        var totalCount = await users.CountAsync(cancellationToken);

        var page = await users
            .OrderByDescending(u => u.CreatedAt)
            .ThenBy(u => u.Email)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return Result<GetAdminUsersResponse>.Success(new GetAdminUsersResponse(
            page.Select(AdminUserDto.From).ToList(),
            totalCount,
            query.Page,
            query.PageSize));
    }

    private static Result<GetAdminUsersResponse> Fail(string description) =>
        Result<GetAdminUsersResponse>.Failure(Error.Validation("Admin.InvalidUserFilter", description));

    private static string EscapeLike(string value) =>
        value
            .Replace(LikeEscape.ToString(), $"{LikeEscape}{LikeEscape}", StringComparison.Ordinal)
            .Replace("%", $"{LikeEscape}%", StringComparison.Ordinal)
            .Replace("_", $"{LikeEscape}_", StringComparison.Ordinal)
            .Replace("[", $"{LikeEscape}[", StringComparison.Ordinal);

    // null role = no filter ("All").
    private static bool TryParseRole(string? value, out string? role)
    {
        role = null;
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var candidate in new[] { UserRoles.Student, UserRoles.Tutor, UserRoles.Admin })
        {
            if (candidate.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                role = candidate;
                return true;
            }
        }

        return false;
    }

    // null = no filter; true = suspended only; false = active only.
    private static bool TryParseStatus(string? value, out bool? isSuspended)
    {
        isSuspended = null;
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (value.Trim().Equals("Active", StringComparison.OrdinalIgnoreCase))
        {
            isSuspended = false;
            return true;
        }

        if (value.Trim().Equals("Suspended", StringComparison.OrdinalIgnoreCase))
        {
            isSuspended = true;
            return true;
        }

        return false;
    }
}
