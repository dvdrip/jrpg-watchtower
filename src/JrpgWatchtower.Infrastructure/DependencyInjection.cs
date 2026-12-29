using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Infrastructure.AI;
using JrpgWatchtower.Infrastructure.Dashboard;
using JrpgWatchtower.Infrastructure.NewsSources;
using JrpgWatchtower.Infrastructure.Persistence;
using JrpgWatchtower.Infrastructure.Publishing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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
            client.DefaultRequestHeaders.UserAgent.ParseAdd("JRPG-Watchtower/1.0");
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
        services.AddScoped<IStoryClassificationService, OpenAiStoryClassificationService>();
        services.AddScoped<IStoryResearchService, OpenAiStoryResearchService>();
        services.AddScoped<IEditorialEvaluationService, OpenAiEditorialEvaluationService>();
        services.AddScoped<IArticleWritingService, OpenAiArticleWritingService>();
        services.AddScoped<ArticleWritingPipeline>();
        services.AddScoped<INewsProcessingService, NewsProcessingService>();
        services.AddOptions<SubstackPublishingOptions>()
            .Bind(configuration.GetSection(SubstackPublishingOptions.SectionName));
        services.AddScoped<IArticlePublishingService, SubstackPublishingService>();
        services.AddScoped<IPublishingProcessor, PublishingProcessor>();
        services.AddScoped<IDashboardQueryService, DashboardQueryService>();
        services.AddScoped<IWatchlistService, WatchlistService>();
        services.AddScoped<INewsSourceService, NewsSourceService>();

        return services;
    }
}
