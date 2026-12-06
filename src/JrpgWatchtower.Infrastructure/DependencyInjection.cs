using JrpgWatchtower.Infrastructure.Persistence;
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

        return services;
    }
}
