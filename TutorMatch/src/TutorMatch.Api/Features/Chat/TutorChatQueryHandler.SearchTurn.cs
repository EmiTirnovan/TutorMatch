using System.ComponentModel;
using Microsoft.Extensions.Logging;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.SemanticSearch;

namespace TutorMatch.Api.Features.Chat;

public sealed partial class TutorChatQueryHandler
{
    /// <summary>
    /// Backs the <c>search_tutors</c> tool for one chat request: grounds the search in the conversation and remembers
    /// what it found, so the reply's cards come only from real search results.
    /// </summary>
    private sealed class TutorSearchTurn
    {
        private readonly IQueryHandler<SemanticSearchQuery, Result<SemanticSearchResponse>> _searchHandler;
        private readonly ILogger _logger;
        private readonly List<string> _earlierReplies;
        private readonly string _recentStudentText;
        private readonly bool _studentGaveBudget;

        public TutorSearchTurn(
            IQueryHandler<SemanticSearchQuery, Result<SemanticSearchResponse>> searchHandler,
            ILogger logger,
            IReadOnlyList<TutorChatMessage> conversation)
        {
            _searchHandler = searchHandler;
            _logger = logger;
            _earlierReplies = conversation.Where(m => IsAssistant(m.Role)).Select(m => m.Content).ToList();

            // The model often searches with only the last message ("prefer să nu spun"); the student's recent words keep the subject in the query.
            // shortcut: a subject change within the last few messages blends both subjects, upgrade if students switch subjects mid-chat.
            _recentStudentText = string.Join(" ", conversation
                .Where(m => IsUser(m.Role))
                .TakeLast(RecentStudentMessagesInSearch)
                .Select(m => m.Content));

            // The model reads prices it quoted itself as the student's budget; a budget counts only if the student wrote one.
            _studentGaveBudget = conversation.Any(m => IsUser(m.Role) && StudentBudgetRegex().IsMatch(m.Content));
        }

        public bool Searched { get; private set; }

        public IReadOnlyList<SemanticSearchResultItem> FoundTutors { get; private set; } = [];

        public bool WasSuggestedEarlier(string tutorName) =>
            _earlierReplies.Any(reply => reply.Contains(tutorName, StringComparison.OrdinalIgnoreCase));

        // The parameter names and descriptions form the tool schema the model sees.
        public async Task<object> SearchAsync(
            [Description("Ce caută elevul, adunat din toată conversația, nu doar din ultimul mesaj: materia, iar dacă le știi, nivelul și alte detalii.")] string need,
            [Description("Prețul maxim pe oră în lei, doar dacă elevul a spus un buget.")] decimal? maxHourlyRate = null,
            CancellationToken token = default)
        {
            Searched = true;
            var all = await RunSearchAsync(new SemanticSearchQuery($"{need}. {_recentStudentText}"), token);
            var budget = _studentGaveBudget ? maxHourlyRate : null;
            var withinBudget = all.Where(t => budget is null || t.HourlyRate <= budget).ToList();
            // Nobody within budget: offer the nearest tutors anyway, flagged, rather than "nobody found".
            FoundTutors = withinBudget.Count > 0 ? withinBudget : all;
            if (FoundTutors.Count == 0)
            {
                // Small models read an empty list as permission to make tutors up; say it in words.
                return NoResultsForModel;
            }

            return FoundTutors.Select(t => new
            {
                t.Name,
                t.HourlyRate,
                t.Subjects,
                OverBudget = budget is not null && t.HourlyRate > budget,
                // The model keeps no search results between turns; this lets it honour "show me someone else".
                AlreadySuggested = WasSuggestedEarlier(t.Name),
                Bio = t.Bio.Length > MaxBioLengthForModel ? t.Bio[..MaxBioLengthForModel] : t.Bio
            }).ToList();
        }

        private async Task<IReadOnlyList<SemanticSearchResultItem>> RunSearchAsync(SemanticSearchQuery search, CancellationToken token)
        {
            var result = await _searchHandler.HandleAsync(search, token);
            // A cold embedding model misses the search page's short budget and drops to an empty keyword search;
            // by the second try it has usually loaded, and the chat can afford the few extra seconds.
            if (result.IsSuccess && result.Value.Mode == SemanticSearchQueryHandler.ModeKeyword && result.Value.Results.Count == 0)
            {
                _logger.LogInformation("Semantic search fell back to an empty keyword search; trying once more");
                result = await _searchHandler.HandleAsync(search, token);
            }

            return result.IsSuccess ? result.Value.Results : [];
        }
    }
}
