using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace JrpgWatchtower.Infrastructure.AI;

public sealed class LocalAiOptions
{
    public const string SectionName = "LocalAi";

    public string? Model { get; set; }
    public string BaseUrl { get; set; } = "http://localhost:11434";
}

public sealed class OllamaClient(HttpClient httpClient, IOptions<LocalAiOptions> options) : IStructuredAiClient
{
    // Ollama's default of 4096 tokens is too small for a long post, and it cuts the rest off silently.
    private const int ContextTokens = 16384;

    public async Task<AiOutput<T>> GenerateAsync<T>(AiRequest request, CancellationToken cancellationToken)
        where T : class
    {
        var model = options.Value.Model!;
        var body = new JsonObject
        {
            ["model"] = model,
            ["stream"] = false,
            ["format"] = request.Schema.DeepClone(),
            ["options"] = new JsonObject { ["num_ctx"] = ContextTokens },
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = request.SystemMessage },
                new JsonObject { ["role"] = "user", ["content"] = request.UserMessage })
        };
        using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using var response = await httpClient.PostAsync("api/chat", content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Ollama returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}) for model {model}.",
                null,
                response.StatusCode);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = document.RootElement;
        var reason = root.TryGetProperty("done_reason", out var done) ? done.GetString() : null;
        if (reason != "stop")
        {
            throw new InvalidOperationException($"Ollama did not complete the response (reason: {reason ?? "missing"}).");
        }

        var text = root.GetProperty("message").GetProperty("content").GetString()!;
        return new AiOutput<T>(AiRequest.Parse<T>(text, "Ollama"), model);
    }
}
