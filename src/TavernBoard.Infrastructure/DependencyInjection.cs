using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TavernBoard.Application.Interfaces;
using TavernBoard.Infrastructure.Dashboard;
using TavernBoard.Infrastructure.NewsSources;
using TavernBoard.Infrastructure.Persistence;
using TavernBoard.Infrastructure.Steam;

namespace TavernBoard.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("TavernBoard")
            ?? throw new InvalidOperationException("ConnectionStrings:TavernBoard is required.");

        services.AddDbContext<TavernBoardDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.MigrationsAssembly(typeof(TavernBoardDbContext).Assembly.FullName)));
        services.AddHttpClient("NewsFeeds", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Tavern-Board/1.0");
        }).ConfigurePrimaryHttpMessageHandler(provider =>
            FeedHttpHandler.Create(provider.GetRequiredService<IFeedAddressPolicy>()));
        services.AddSingleton<IFeedAddressPolicy, PublicAddressPolicy>();
        services.AddScoped<INewsSourceProvider, RssNewsSourceProvider>();
        services.AddScoped<IRssDiscoveryService, RssDiscoveryService>();
        services.AddSingleton(TimeProvider.System);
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
