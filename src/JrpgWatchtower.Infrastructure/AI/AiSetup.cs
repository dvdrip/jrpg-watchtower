using Microsoft.Extensions.Options;

namespace JrpgWatchtower.Infrastructure.AI;

/// <summary>Decides which AI services to use. The free ones win, so nothing is charged by surprise.</summary>
public sealed class AiSetup(
    IOptions<GeminiOptions> gemini,
    IOptions<LocalAiOptions> local,
    IOptions<OpenAiOptions> openAi)
{
    public bool HasGemini => !string.IsNullOrWhiteSpace(gemini.Value.ApiKey);
    public bool HasLocal => !string.IsNullOrWhiteSpace(local.Value.Model);
    public bool IsFree => HasGemini || HasLocal;
    public bool IsConfigured => IsFree || !string.IsNullOrWhiteSpace(openAi.Value.ApiKey);
}
