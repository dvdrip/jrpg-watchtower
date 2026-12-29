using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using JrpgWatchtower.Infrastructure.AI;
using Microsoft.Extensions.Options;

namespace JrpgWatchtower.UnitTests.Ai;

public class OpenAiResponsesClientTests
{
    [Fact]
    public async Task GenerateStructuredAsync_SendsSchemaAndWebSearchAndReadsOutput()
    {
        var handler = new StubHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("Bearer test-key", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse(
                """{"status":"completed","output":[{"type":"message","content":[{"type":"output_text","text":"{\"value\":\"verified\"}"}]}]}"""));
        });
        var client = CreateClient(handler);

        var (result, _) = await client.GenerateWithSourcesAsync<TestOutput>(
            new AiRequest(
                "System instructions",
                "Story input",
                "test_output",
                JsonNode.Parse("""{"type":"object","properties":{"value":{"type":"string"}},"required":["value"],"additionalProperties":false}""")!),
            enableWebSearch: true,
            CancellationToken.None);

        Assert.Equal("verified", result.Value);
        Assert.NotNull(handler.RequestBody);
        Assert.Equal("gpt-4.1-mini", handler.RequestBody["model"]!.GetValue<string>());
        Assert.Equal("web_search", handler.RequestBody["tools"]![0]!["type"]!.GetValue<string>());
        Assert.Equal("json_schema", handler.RequestBody["text"]!["format"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public async Task GenerateStructuredAsync_WithoutApiKeyFailsBeforeSending()
    {
        var handler = new StubHandler((_, _) => throw new InvalidOperationException("Request should not be sent."));
        var client = new OpenAiResponsesClient(
            new HttpClient(handler),
            Options.Create(new OpenAiOptions { Model = "gpt-4.1-mini" }));

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.GenerateAsync<TestOutput>(
            new AiRequest(
                "System instructions",
                "Story input",
                "test_output",
                JsonNode.Parse("""{"type":"object"}""")!),
            CancellationToken.None));
    }

    private static OpenAiResponsesClient CreateClient(StubHandler handler)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.openai.com/v1/")
        };
        return new OpenAiResponsesClient(
            httpClient,
            Options.Create(new OpenAiOptions { ApiKey = "test-key", Model = "gpt-4.1-mini" }));
    }

    private static HttpResponseMessage JsonResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private sealed record TestOutput(string Value);

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public JsonObject? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Content is not null)
            {
                RequestBody = JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken))!.AsObject();
            }

            return await send(request, cancellationToken);
        }
    }
}
