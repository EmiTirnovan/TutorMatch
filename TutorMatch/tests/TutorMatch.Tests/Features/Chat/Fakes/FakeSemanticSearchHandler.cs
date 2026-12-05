using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.SemanticSearch;

namespace TutorMatch.Tests.Features.Chat.Fakes;

public sealed class FakeSemanticSearchHandler : IQueryHandler<SemanticSearchQuery, Result<SemanticSearchResponse>>
{
    public List<string> ReceivedQueries { get; } = [];
    public IReadOnlyList<SemanticSearchResultItem> Results { get; set; } = [];

    public Task<Result<SemanticSearchResponse>> HandleAsync(
        SemanticSearchQuery query,
        CancellationToken cancellationToken = default)
    {
        ReceivedQueries.Add(query.Query);
        return Task.FromResult(Result<SemanticSearchResponse>.Success(
            new SemanticSearchResponse(Results, SemanticSearchQueryHandler.ModeSemantic)));
    }
}
