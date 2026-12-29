using System.Net;
using Microsoft.Extensions.Logging;

namespace JrpgWatchtower.Infrastructure.AI;

/// <summary>Remembers when Gemini may be tried again. Shared by all requests.</summary>
public sealed class GeminiPause(TimeProvider time)
{
    private static readonly TimeSpan Length = TimeSpan.FromMinutes(10);
    private long untilTicks;

    public bool IsActive => time.GetUtcNow().Ticks < Interlocked.Read(ref untilTicks);

    public void Start() => Interlocked.Exchange(ref untilTicks, (time.GetUtcNow() + Length).Ticks);
}

/// <summary>Uses Gemini's free tier, and the local model while Gemini is out of quota or down.</summary>
public sealed class FreeAiClient(
    AiSetup setup,
    GeminiClient gemini,
    OllamaClient local,
    GeminiPause pause,
    ILogger<FreeAiClient> logger) : IStructuredAiClient
{
    public async Task<AiOutput<T>> GenerateAsync<T>(AiRequest request, CancellationToken cancellationToken)
        where T : class
    {
        if (setup.HasGemini && !(setup.HasLocal && pause.IsActive))
        {
            try
            {
                return await gemini.GenerateAsync<T>(request, cancellationToken);
            }
            catch (Exception exception) when (
                setup.HasLocal && !cancellationToken.IsCancellationRequested && IsUnavailable(exception))
            {
                pause.Start();
                logger.LogWarning("Gemini is unavailable ({Reason}); using the local model for now", exception.Message);
            }
        }

        return await local.GenerateAsync<T>(request, cancellationToken);
    }

    // A wrong key or model name is not listed: switching over would hide the mistake.
    private static bool IsUnavailable(Exception exception) => exception
        is TaskCanceledException
        or HttpRequestException
        {
            StatusCode: null
                or HttpStatusCode.RequestTimeout
                or HttpStatusCode.TooManyRequests
                or >= HttpStatusCode.InternalServerError
        };
}
