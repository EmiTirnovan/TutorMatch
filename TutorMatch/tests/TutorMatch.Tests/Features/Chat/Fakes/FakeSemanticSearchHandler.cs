using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.SemanticSearch;

namespace TutorMatch.Tests.Features.Chat.Fakes;

public sealed class FakeSemanticSearchHandler : IQueryHandler<SemanticSearchQuery, Result<SemanticSearchResponse>>
{
    public List<string> ReceivedQueries { get; } = [];
    public IReadOnlyList<SemanticSearchResultItem> Results { get; set; } = [];

    /// <summary>How many first calls answer like a cold embedding model: an empty keyword fallback.</summary>
    public int EmptyKeywordFallbacks { get; set; }

    public Task<Result<SemanticSearchResponse>> HandleAsync(
        SemanticSearchQuery query,
        CancellationToken cancellationToken = default)
    {
        ReceivedQueries.Add(query.Query);
        var response = ReceivedQueries.Count <= EmptyKeywordFallbacks
            ? new SemanticSearchResponse([], SemanticSearchQueryHandler.ModeKeyword)
            : new SemanticSearchResponse(Results, SemanticSearchQueryHandler.ModeSemantic);
        return Task.FromResult(Result<SemanticSearchResponse>.Success(response));
    }
}
