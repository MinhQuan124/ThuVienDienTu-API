using Microsoft.Extensions.Hosting;

public class ExpireHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    public ExpireHostedService(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using var scope = _scopeFactory.CreateScope();

            var service =
                scope.ServiceProvider.GetRequiredService<IExpireService>();

            await service.HandleExpireAsync();

            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}