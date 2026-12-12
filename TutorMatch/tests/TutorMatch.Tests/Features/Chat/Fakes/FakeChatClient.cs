using Microsoft.Extensions.AI;

namespace TutorMatch.Tests.Features.Chat.Fakes;

/// <summary>Returns scripted responses in order and records every request it receives.</summary>
public sealed class FakeChatClient : IChatClient
{
    private readonly Queue<Func<ChatResponse>> _responses = new();

    public List<List<ChatMessage>> ReceivedMessages { get; } = [];
    public List<ChatOptions?> ReceivedOptions { get; } = [];
    public Exception? ExceptionToThrow { get; set; }

    public FakeChatClient Replies(string text)
    {
        var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, text));
        _responses.Enqueue(() => response);
        return this;
    }

    /// <summary>Fails only the next scripted call, e.g. a timeout on the retry.</summary>
    public FakeChatClient Throws(Exception exception)
    {
        _responses.Enqueue(() => throw exception);
        return this;
    }

    public FakeChatClient CallsTool(string toolName, IDictionary<string, object?> arguments)
    {
        var response = new ChatResponse(new ChatMessage(
            ChatRole.Assistant,
            [new FunctionCallContent("call-1", toolName, arguments)]));
        _responses.Enqueue(() => response);
        return this;
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ReceivedMessages.Add(messages.ToList());
        ReceivedOptions.Add(options);

        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return Task.FromResult(_responses.Dequeue()());
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
