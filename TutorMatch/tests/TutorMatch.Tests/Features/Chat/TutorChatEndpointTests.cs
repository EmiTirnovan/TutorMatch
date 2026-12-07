using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.Chat;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Tests.Common;
using TutorMatch.Tests.Features.Chat.Fakes;

namespace TutorMatch.Tests.Features.Chat;

public class TutorChatEndpointTests : IDisposable
{
    private const string Route = "/api/v2/chat";
    private const string ConnectionString = "Data Source=tutor-chat-endpoint;Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _connection;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly FakeChatClient _chatClient = new();

    public TutorChatEndpointTests()
    {
        _connection = new SqliteConnection(ConnectionString);
        _connection.Open();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                var dbDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<TutorMatchDbContext>));
                if (dbDescriptor != null) services.Remove(dbDescriptor);
                services.AddDbContext<TutorMatchDbContext>(options => options.UseSqlite(ConnectionString));

                // Replace the model (not the function-invocation wrapper's inner client) so no network call is made.
                services.RemoveAll<IChatClient>();
                services.AddSingleton<IChatClient>(new FunctionInvokingChatClient(_chatClient));
            });
        });

        _client = _factory.CreateClient();
        _client.AuthenticateAs(_factory, Guid.NewGuid(), "Student");
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Given_ValidConversation_When_Posting_Then_ReturnsOkWithReply()
    {
        // Arrange
        _chatClient.Replies("La ce materie ai nevoie de ajutor?");

        // Act
        var response = await _client.PostAsJsonAsync(Route, new { messages = new[] { new { role = "user", content = "Salut" } } });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<TutorChatResponse>();
        body!.Reply.Should().Be("La ce materie ai nevoie de ajutor?");
        body.SuggestedTutors.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ConversationEndingWithAssistant_When_Posting_Then_ReturnsBadRequest()
    {
        // Act
        var response = await _client.PostAsJsonAsync(Route, new { messages = new[] { new { role = "assistant", content = "Bună" } } });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        error!.Code.Should().Be(TutorChatErrors.LastMessageNotFromUser.Code);
    }

    [Fact]
    public async Task Given_ModelUnreachable_When_Posting_Then_ReturnsServiceUnavailable()
    {
        // Arrange
        _chatClient.ExceptionToThrow = new HttpRequestException("connection refused");

        // Act
        var response = await _client.PostAsJsonAsync(Route, new { messages = new[] { new { role = "user", content = "Salut" } } });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        error!.Code.Should().Be(TutorChatErrors.Unavailable.Code);
    }
}
