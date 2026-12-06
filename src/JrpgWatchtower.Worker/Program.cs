using JrpgWatchtower.Worker;
using Hangfire;
using JrpgWatchtower.Infrastructure;
using JrpgWatchtower.Application.Interfaces;

var builder = Host.CreateApplicationBuilder(args);

var hangfireConnectionString = builder.Configuration.GetConnectionString("JrpgWatchtower")
    ?? throw new InvalidOperationException("ConnectionStrings:JrpgWatchtower is required.");

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHangfire(configuration => configuration
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(hangfireConnectionString));
builder.Services.AddHangfireServer();
RecurringJob.AddOrUpdate<IRssDiscoveryService>(
    "rss-discovery",
    service => service.DiscoverAsync(CancellationToken.None),
    "*/30 * * * *");
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
