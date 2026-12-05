using System.ComponentModel.DataAnnotations;

namespace TutorMatch.Api.Features.Chat;

/// <summary>
/// Settings for the conversational model. Any OpenAI-compatible endpoint works:
/// local Ollama (http://localhost:11434/v1) or Azure OpenAI (https://&lt;resource&gt;.openai.azure.com/openai/v1/).
/// </summary>
public sealed class TutorChatOptions
{
    public const string SectionName = "TutorChat";

    [Required, Url]
    public string BaseUrl { get; set; } = "http://localhost:11434/v1";

    // For Azure OpenAI this is the deployment name. Plain "qwen3:4b" is the thinking-only build (~3000 hidden tokens per reply).
    [Required]
    public string Model { get; set; } = "qwen3:4b-instruct";

    // Ollama ignores the key but the OpenAI client requires one; real keys go in user-secrets / App Settings.
    [Required]
    public string ApiKey { get; set; } = "ollama";

    [Range(5, 300)]
    public int TimeoutSeconds { get; set; } = 90;

    [Range(1, 50)]
    public int MaxMessages { get; set; } = 20;

    [Range(1, 10_000)]
    public int MaxMessageLength { get; set; } = 1000;
}
