using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitWorker.Services;

class Program
{
    static async Task Main(string[] args)
    {
        var host = Host.CreateDefaultBuilder(args)
            .ConfigureServices((context, services) =>
            {
                services.AddSingleton<PingService>();
                services.AddHostedService<RabbitWorkerService>();
            })
            .Build();

        await host.RunAsync();
    }
}
