using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Sessions;

namespace TutorMatch.Api.Features.Sessions.GetSessions;

public class GetSessionsQueryHandler : IQueryHandler<GetSessionsQuery, Result<List<GetSessionsResponse>>>
{
    private readonly ISessionRepository _repository;

    public GetSessionsQueryHandler(ISessionRepository repository)
    {
        _repository = repository;
    }

    public Task<Result<List<GetSessionsResponse>>> HandleAsync(GetSessionsQuery query, CancellationToken cancellationToken = default)
    {
        if (query.UserId == Guid.Empty)
        {
            return Task.FromResult(Result<List<GetSessionsResponse>>.Success(new List<GetSessionsResponse>()));
        }

        var sessions = _repository.GetByUserId(query.UserId)
            .Select(session => new GetSessionsResponse(
                session.Id,
                session.TutorId,
                session.StudentId,
                session.StartTime,
                session.EndTime,
                session.Status,
                session.Version,
                session.Subject,
                session.Notes,
                session.Type,
                session.MeetingLink,
                session.LocationName,
                session.Latitude,
                session.Longitude))
            .ToList();

        return Task.FromResult(Result<List<GetSessionsResponse>>.Success(sessions));
    }
}
