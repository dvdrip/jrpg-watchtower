using JrpgWatchtower.Infrastructure.Persistence;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Infrastructure.NewsSources;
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
        });
        services.AddScoped<INewsSourceProvider, RssNewsSourceProvider>();
        services.AddScoped<IRssDiscoveryService, RssDiscoveryService>();

        return services;
    }
}
