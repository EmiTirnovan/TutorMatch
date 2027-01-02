using System.ClientModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenAI;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.Admin.Common;
using TutorMatch.Api.Features.Admin.GetOverview;
using TutorMatch.Api.Features.Admin.GetTutorReports;
using TutorMatch.Api.Features.Admin.GetUsers;
using TutorMatch.Api.Features.Admin.SuspendUser;
using TutorMatch.Api.Features.Admin.UnsuspendUser;
using TutorMatch.Api.Features.Admin.UpdateTutorReport;
using TutorMatch.Api.Features.Analytics.GetStudentAnalytics;
using TutorMatch.Api.Features.Analytics.GetTutorAnalytics;
using TutorMatch.Api.Features.Auth;
using TutorMatch.Api.Features.Auth.Google;
using TutorMatch.Api.Features.Auth.Login;
using TutorMatch.Api.Features.Auth.Logout;
using TutorMatch.Api.Features.Auth.Refresh;
using TutorMatch.Api.Features.Auth.Register;
using TutorMatch.Api.Features.Chat;
using TutorMatch.Api.Features.SemanticSearch;
using TutorMatch.Api.Features.SemanticSearch.Notifications;
using TutorMatch.Api.Features.SemanticSearch.Services;
using TutorMatch.Api.Features.Sessions.BookSession;
using TutorMatch.Api.Features.Sessions.CancelSession;
using TutorMatch.Api.Features.Sessions.CompleteSession;
using TutorMatch.Api.Features.Sessions.DeleteSession;
using TutorMatch.Api.Features.Sessions.GetMySessions;
using TutorMatch.Api.Features.Sessions.GetSessionById;
using TutorMatch.Api.Features.Sessions.GetSessions;
using TutorMatch.Api.Features.Sessions.UpdateSession;
using TutorMatch.Api.Features.Students.GetStudentById;
using TutorMatch.Api.Features.Students.UpdateProfile;
using TutorMatch.Api.Features.Subjects.SuggestSubjects;
using TutorMatch.Api.Features.Tutors.DeleteTutor;
using TutorMatch.Api.Features.Tutors.GetTutorById;
using TutorMatch.Api.Features.Tutors.GetTutors;
using TutorMatch.Api.Features.Discovery.SearchTutors;
using TutorMatch.Api.Features.Discovery.RateSession;
using TutorMatch.Api.Features.Tutors.UpdateAvailability;
using TutorMatch.Api.Features.Tutors.UpdateTutor;

namespace TutorMatch.Api.Features;

// Bootstrapping registration code is excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class DependencyInjection
{
    public static IServiceCollection AddCqrs(this IServiceCollection services)
    {
        // Auth CQRS Handlers
        services.AddScoped<ICommandHandler<RegisterCommand, Result<AuthResponse>>, RegisterCommandHandler>();
        services.AddScoped<ICommandHandler<LoginCommand, Result<AuthResponse>>, LoginCommandHandler>();
        services.AddScoped<ICommandHandler<GoogleAuthCommand, Result<AuthResponse>>, GoogleAuthCommandHandler>();
        services.AddScoped<ICommandHandler<RefreshTokenCommand, Result<AuthResponse>>, RefreshTokenCommandHandler>();
        services.AddScoped<ICommandHandler<LogoutCommand, Result>, LogoutCommandHandler>();

        // Tutors CQRS Handlers
        services.AddScoped<ICommandHandler<UpdateTutorCommand>, UpdateTutorCommandHandler>();
        services.AddScoped<ICommandHandler<UpdateTutorProfileCommand>, UpdateTutorCommandHandler>();
        services.AddScoped<ICommandHandler<UpdateAvailabilityCommand>, UpdateAvailabilityCommandHandler>();
        services.AddScoped<ICommandHandler<DeleteTutorCommand>, DeleteTutorCommandHandler>();
        services.AddScoped<IQueryHandler<GetTutorByIdQuery, Result<GetTutorByIdResponse>>, GetTutorByIdQueryHandler>();
        services.AddScoped<IQueryHandler<GetTutorsQuery, Result<List<TutorSummaryResponse>>>, GetTutorsQueryHandler>();

        // Subjects CQRS Handlers
        services.AddScoped<IQueryHandler<GetSubjectSuggestionsQuery, Result<SubjectSuggestionResponse>>, GetSubjectSuggestionsQueryHandler>();

        // Students CQRS Handlers
        services.AddScoped<ICommandHandler<UpdateStudentProfileCommand>, UpdateStudentProfileCommandHandler>();
        services.AddScoped<IQueryHandler<GetStudentByIdQuery, Result<GetStudentByIdResponse>>, GetStudentByIdQueryHandler>();

        // Sessions CQRS Handlers
        services.AddScoped<ICommandHandler<BookSessionCommand, Result<BookSessionResponse>>, BookSessionCommandHandler>();
        services.AddScoped<ICommandHandler<UpdateSessionCommand>, UpdateSessionCommandHandler>();
        services.AddScoped<ICommandHandler<DeleteSessionCommand>, DeleteSessionCommandHandler>();
        services.AddScoped<ICommandHandler<CancelSessionCommand>, CancelSessionCommandHandler>();
        services.AddScoped<ICommandHandler<CompleteSessionCommand>, CompleteSessionCommandHandler>();
        services.AddScoped<IQueryHandler<GetSessionByIdQuery, Result<GetSessionByIdResponse>>, GetSessionByIdQueryHandler>();
        services.AddScoped<IQueryHandler<GetSessionsQuery, Result<List<GetSessionsResponse>>>, GetSessionsQueryHandler>();
        services.AddScoped<IQueryHandler<GetMySessionsQuery, Result<GetMySessionsResponse>>, GetMySessionsQueryHandler>();

        // Semantic Search Services & Handlers
        services.AddOptions<OllamaOptions>().BindConfiguration(OllamaOptions.SectionName);
        services.AddMemoryCache();
        services.AddSingleton(TutorEmbeddingWriteLock.Shared);
        services.AddHttpClient(OllamaClient.HttpClientName);
        services.AddScoped<IOllamaClient, OllamaClient>();
        services.AddScoped<OllamaHealthService>();
        services.AddScoped<ISearchTutorsFallback, DefaultSearchTutorsFallback>();
        services.AddScoped<TutorSavedNotificationHandler>();
        services.AddHostedService<EmbeddingBackfillBackgroundService>();
        services.AddScoped<IQueryHandler<SemanticSearchQuery, Result<SemanticSearchResponse>>, SemanticSearchQueryHandler>();

        // Tutor chat: OpenAI-compatible client so Ollama and Azure OpenAI differ only in configuration.
        services.AddOptions<TutorChatOptions>()
            .BindConfiguration(TutorChatOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddChatClient(sp =>
            {
                var chatOptions = sp.GetRequiredService<IOptions<TutorChatOptions>>().Value;
                return new OpenAIClient(
                        new ApiKeyCredential(chatOptions.ApiKey),
                        new OpenAIClientOptions
                        {
                            Endpoint = new Uri(chatOptions.BaseUrl),
                            NetworkTimeout = TimeSpan.FromSeconds(chatOptions.TimeoutSeconds)
                        })
                    .GetChatClient(chatOptions.Model)
                    .AsIChatClient();
            })
            .UseFunctionInvocation(configure: client => client.MaximumIterationsPerRequest = 3);
        services.AddScoped<IQueryHandler<TutorChatQuery, Result<TutorChatResponse>>, TutorChatQueryHandler>();

        // Discovery CQRS Handlers
        services.AddScoped<IQueryHandler<SearchTutorsQuery, Result<SearchTutorsResponse>>, SearchTutorsQueryHandler>();
        services.AddScoped<ICommandHandler<RateSessionCommand, Result>, RateSessionCommandHandler>();

        // Analytics CQRS Handlers
        services.AddScoped<IQueryHandler<GetStudentAnalyticsQuery, Result<StudentAnalyticsResponse>>, GetStudentAnalyticsQueryHandler>();
        services.AddScoped<IQueryHandler<GetTutorAnalyticsQuery, Result<TutorAnalyticsResponse>>, GetTutorAnalyticsQueryHandler>();

        // Admin CQRS Handlers
        services.AddScoped<AccountSuspensionService>();
        services.AddScoped<IQueryHandler<GetAdminOverviewQuery, Result<AdminOverviewResponse>>, GetAdminOverviewQueryHandler>();
        services.AddScoped<IQueryHandler<GetAdminUsersQuery, Result<GetAdminUsersResponse>>, GetAdminUsersQueryHandler>();
        services.AddScoped<ICommandHandler<SuspendUserCommand>, SuspendUserCommandHandler>();
        services.AddScoped<ICommandHandler<UnsuspendUserCommand>, UnsuspendUserCommandHandler>();
        services.AddScoped<IQueryHandler<GetAdminTutorReportsQuery, Result<GetAdminTutorReportsResponse>>, GetAdminTutorReportsQueryHandler>();
        services.AddScoped<ICommandHandler<UpdateTutorReportCommand, Result<UpdateTutorReportResponse>>, UpdateTutorReportCommandHandler>();
        
        return services;
    }
}
