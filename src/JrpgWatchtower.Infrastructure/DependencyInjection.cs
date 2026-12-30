using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Infrastructure.AI;
using JrpgWatchtower.Infrastructure.Dashboard;
using JrpgWatchtower.Infrastructure.NewsSources;
using JrpgWatchtower.Infrastructure.Persistence;
using JrpgWatchtower.Infrastructure.Publishing;
using JrpgWatchtower.Infrastructure.Steam;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JrpgWatchtower.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("JrpgWatchtower")
            ?? throw new InvalidOperationException("ConnectionStrings:JrpgWatchtower is required.");

        services.AddDbContext<JrpgWatchtowerDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.MigrationsAssembly(typeof(JrpgWatchtowerDbContext).Assembly.FullName)));
        services.AddHttpClient("NewsFeeds", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Tavern-Board/1.0");
        }).ConfigurePrimaryHttpMessageHandler(provider =>
            FeedHttpHandler.Create(provider.GetRequiredService<IFeedAddressPolicy>()));
        services.AddSingleton<IFeedAddressPolicy, PublicAddressPolicy>();
        services.AddScoped<INewsSourceProvider, RssNewsSourceProvider>();
        services.AddScoped<IRssDiscoveryService, RssDiscoveryService>();
        services.AddOptions<OpenAiOptions>()
            .Bind(configuration.GetSection(OpenAiOptions.SectionName))
            .PostConfigure(options =>
            {
                options.ApiKey ??= Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            });
        services.AddOptions<GeminiOptions>()
            .Bind(configuration.GetSection(GeminiOptions.SectionName))
            .PostConfigure(options =>
            {
                options.ApiKey ??= Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            });
        services.AddOptions<LocalAiOptions>()
            .Bind(configuration.GetSection(LocalAiOptions.SectionName));
        services.AddOptions<EditorialThresholdOptions>()
            .Bind(configuration.GetSection(EditorialThresholdOptions.SectionName))
            .Validate(options =>
                    options.MinimumRelevanceScore is >= 0 and <= 100 &&
                    options.MinimumNewsworthinessScore is >= 0 and <= 100,
                "Editorial thresholds must be between 0 and 100.");
        services.AddHttpClient<OpenAiResponsesClient>(client =>
        {
            client.BaseAddress = new Uri("https://api.openai.com/v1/");
            client.Timeout = TimeSpan.FromMinutes(2);
        });
        services.AddHttpClient<GeminiClient>(client =>
        {
            client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
            client.Timeout = TimeSpan.FromMinutes(2);
        });
        services.AddHttpClient<OllamaClient>((provider, client) =>
        {
            client.BaseAddress = new Uri(provider.GetRequiredService<IOptions<LocalAiOptions>>().Value.BaseUrl);
            // A model on this PC can be slow, and the first call has to load it.
            client.Timeout = TimeSpan.FromMinutes(10);
        });
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<GeminiPause>();
        services.AddSingleton<AiSetup>();
        services.AddScoped<FreeAiClient>();
        services.AddScoped<IStructuredAiClient>(provider => provider.GetRequiredService<AiSetup>().IsFree
            ? provider.GetRequiredService<FreeAiClient>()
            : provider.GetRequiredService<OpenAiResponsesClient>());
        services.AddScoped<IStoryClassificationService, AiStoryClassificationService>();
        services.AddScoped<IStoryResearchService>(provider => provider.GetRequiredService<AiSetup>().IsFree
            ? new OfficialPostResearchService(provider.GetRequiredService<IStructuredAiClient>())
            : new OpenAiStoryResearchService(provider.GetRequiredService<OpenAiResponsesClient>()));
        services.AddScoped<IEditorialEvaluationService, AiEditorialEvaluationService>();
        services.AddScoped<IArticleWritingService, AiArticleWritingService>();
        services.AddScoped<ArticleWritingPipeline>();
        services.AddScoped<INewsProcessingService, NewsProcessingService>();
        services.AddOptions<SubstackPublishingOptions>()
            .Bind(configuration.GetSection(SubstackPublishingOptions.SectionName));
        services.AddScoped<IArticlePublishingService, SubstackPublishingService>();
        services.AddScoped<IPublishingProcessor, PublishingProcessor>();
        services.AddScoped<IDashboardQueryService, DashboardQueryService>();
        services.AddScoped<IWatchlistService, WatchlistService>();
        services.AddScoped<INewsSourceService, NewsSourceService>();
        services.AddOptions<SteamOptions>()
            .Bind(configuration.GetSection(SteamOptions.SectionName));
        services.AddHttpClient<SteamStoreClient>(client =>
        {
            client.MaxResponseContentBufferSize = 10 * 1024 * 1024;
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Tavern-Board/1.0");
        });
        services.AddScoped<IUpcomingGamesService, UpcomingGamesService>();
        services.AddScoped<IReleasedGamesService, ReleasedGamesService>();

        return services;
    }
}
