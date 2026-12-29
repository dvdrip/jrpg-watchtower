using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace JrpgWatchtower.Infrastructure.AI;

public sealed class GeminiOptions
{
    public const string SectionName = "Gemini";

    public string? ApiKey { get; set; }
    public string Model { get; set; } = "gemini-3.5-flash-lite";
}

public sealed class GeminiClient(HttpClient httpClient, IOptions<GeminiOptions> options) : IStructuredAiClient
{
    public async Task<AiOutput<T>> GenerateAsync<T>(AiRequest request, CancellationToken cancellationToken)
        where T : class
    {
        var model = options.Value.Model;
        var body = new JsonObject
        {
            ["systemInstruction"] = Content(request.SystemMessage),
            ["contents"] = new JsonArray(Content(request.UserMessage, "user")),
            ["generationConfig"] = new JsonObject
            {
                ["responseMimeType"] = "application/json",
                ["responseJsonSchema"] = request.Schema.DeepClone()
            }
        };
        using var message = new HttpRequestMessage(
            HttpMethod.Post,
            $"v1beta/models/{Uri.EscapeDataString(model)}:generateContent")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        message.Headers.Add("x-goog-api-key", options.Value.ApiKey);

        using var response = await httpClient.SendAsync(message, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            // Google answers 400 to a bad key, which would otherwise look like a problem with the story.
            var status = response.StatusCode == HttpStatusCode.BadRequest && json.Contains("API_KEY_INVALID")
                ? HttpStatusCode.Unauthorized
                : response.StatusCode;
            throw new HttpRequestException($"Gemini returned HTTP {(int)status} ({status}).", null, status);
        }

        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            throw new InvalidOperationException("Gemini gave no answer; it may have blocked the request.");
        }

        var candidate = candidates[0];
        var reason = candidate.TryGetProperty("finishReason", out var finish) ? finish.GetString() : null;
        if (reason != "STOP")
        {
            throw new InvalidOperationException($"Gemini did not complete the response (reason: {reason ?? "missing"}).");
        }

        var text = string.Concat(candidate.GetProperty("content").GetProperty("parts").EnumerateArray()
            .Where(part => !part.TryGetProperty("thought", out var thought) || !thought.GetBoolean())
            .Select(part => part.TryGetProperty("text", out var value) ? value.GetString() : null));
        return new AiOutput<T>(AiRequest.Parse<T>(text, "Gemini"), model);
    }

    private static JsonObject Content(string text, string? role = null)
    {
        var content = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = text }) };
        if (role is not null)
        {
            content["role"] = role;
        }

        return content;
    }
}
