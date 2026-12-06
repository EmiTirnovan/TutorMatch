using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Chat;

/// <summary>The whole conversation so far; the server keeps no chat state between requests.</summary>
public sealed record TutorChatQuery(IReadOnlyList<TutorChatMessage> Messages) : IQuery<Result<TutorChatResponse>>;

/// <param name="Role">"user" or "assistant". Clients cannot send system messages.</param>
public sealed record TutorChatMessage(string Role, string Content);

public sealed record TutorChatResponse(string Reply, IReadOnlyList<SuggestedTutor> SuggestedTutors);

public sealed record SuggestedTutor(
    Guid TutorId,
    string Name,
    decimal HourlyRate,
    IReadOnlyList<string> Subjects);
