using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using JrpgWatchtower.Application.Services;
using Microsoft.Extensions.Options;

namespace JrpgWatchtower.Infrastructure.AI;

public sealed class OpenAiOptions
{
    public const string SectionName = "OpenAI";

    public string? ApiKey { get; set; }
    public string Model { get; set; } = "gpt-4.1-mini";
}

public sealed class OpenAiResponsesClient(
    HttpClient httpClient,
    IOptions<OpenAiOptions> options) : IStructuredAiClient
{
    public async Task<AiOutput<T>> GenerateAsync<T>(AiRequest request, CancellationToken cancellationToken)
        where T : class
    {
        var (output, _) = await GenerateWithSourcesAsync<T>(request, enableWebSearch: false, cancellationToken);
        return new AiOutput<T>(output, options.Value.Model);
    }

    // SearchedUrls are the normalized URLs that the web search tool itself reported.
    public async Task<(T Output, IReadOnlySet<string> SearchedUrls)> GenerateWithSourcesAsync<T>(
        AiRequest request,
        bool enableWebSearch,
        CancellationToken cancellationToken)
        where T : class
    {
        var apiKey = options.Value.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "OpenAI is not configured. Set the OpenAI:ApiKey configuration value (for example, OPENAI_API_KEY).");
        }
        if (string.IsNullOrWhiteSpace(options.Value.Model))
        {
            throw new InvalidOperationException("OpenAI:Model must not be empty.");
        }

        var requestBody = new JsonObject
        {
            ["model"] = options.Value.Model,
            ["input"] = new JsonArray
            {
                new JsonObject { ["role"] = "system", ["content"] = request.SystemMessage },
                new JsonObject
                {
                    ["role"] = "user",
                    ["content"] = request.UserMessage
                }
            },
            ["text"] = new JsonObject
            {
                ["format"] = new JsonObject
                {
                    ["type"] = "json_schema",
                    ["name"] = request.SchemaName,
                    ["strict"] = true,
                    ["schema"] = request.Schema.DeepClone()
                }
            }
        };

        if (enableWebSearch)
        {
            requestBody["tools"] = new JsonArray
            {
                new JsonObject { ["type"] = "web_search" }
            };
            requestBody["include"] = new JsonArray("web_search_call.action.sources");
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, "responses")
        {
            Content = new StringContent(requestBody.ToJsonString(), System.Text.Encoding.UTF8, "application/json")
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = await httpClient.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"OpenAI Responses API returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
                null,
                response.StatusCode);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = document.RootElement;
        var status = root.TryGetProperty("status", out var statusElement)
            ? statusElement.GetString()
            : null;
        if (!string.Equals(status, "completed", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"OpenAI did not complete the response (status: {status ?? "missing"}).");
        }

        foreach (var output in root.GetProperty("output").EnumerateArray())
        {
            if (!output.TryGetProperty("content", out var content))
            {
                continue;
            }

            foreach (var item in content.EnumerateArray())
            {
                if (item.TryGetProperty("type", out var type) &&
                    string.Equals(type.GetString(), "refusal", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("OpenAI refused the structured request.");
                }

                if (item.TryGetProperty("type", out type) &&
                    string.Equals(type.GetString(), "output_text", StringComparison.Ordinal) &&
                    item.TryGetProperty("text", out var text))
                {
                    var result = AiRequest.Parse<T>(text.GetString()!, "OpenAI");
                    return (result, ReadSearchedUrls(root));
                }
            }
        }

        throw new InvalidOperationException("OpenAI completed the response without structured output.");
    }

    private static HashSet<string> ReadSearchedUrls(JsonElement root)
    {
        var urls = new HashSet<string>(StringComparer.Ordinal);
        foreach (var output in root.GetProperty("output").EnumerateArray())
        {
            if (!output.TryGetProperty("type", out var type) ||
                type.GetString() != "web_search_call" ||
                !output.TryGetProperty("action", out var action) ||
                action.ValueKind != JsonValueKind.Object ||
                !action.TryGetProperty("sources", out var sources) ||
                sources.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var source in sources.EnumerateArray())
            {
                if (source.ValueKind == JsonValueKind.Object &&
                    source.TryGetProperty("url", out var url) &&
                    url.ValueKind == JsonValueKind.String &&
                    SourceUrl.TryNormalize(url.GetString(), out var normalizedUrl))
                {
                    urls.Add(normalizedUrl);
                }
            }
        }

        return urls;
    }
}
