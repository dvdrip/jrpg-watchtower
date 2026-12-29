using JrpgWatchtower.Worker;

var host = WorkerHost.Build(args);
WorkerHost.RegisterRecurringJobs(host.Services);
host.Run();
