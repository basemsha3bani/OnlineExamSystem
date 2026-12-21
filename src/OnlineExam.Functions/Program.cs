using DataRepository.GateWay;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices(services =>
    {
        var connection = Environment.GetEnvironmentVariable("SqlConnectionString");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Set SqlConnectionString before starting the worker.");

        services.AddSingleton<DataBaseConnectionConfiguration>();
        services.AddDbContext<DbConext>(options => options.UseSqlServer(connection));
    })
    .Build();

await host.RunAsync();
