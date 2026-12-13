namespace DayClose.Api.Services;

public class AdoPollHostedService(IServiceScopeFactory scopeFactory, IConfiguration config, ILogger<AdoPollHostedService> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = config.GetValue("PONTO_ADO_POLL_SECONDS", 300);
        if (string.IsNullOrEmpty(config["AZURE_DEVOPS_PAT_INPART"]))
        {
            log.LogWarning("ADO poll desativado: sem AZURE_DEVOPS_PAT_INPART");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var ado = scope.ServiceProvider.GetRequiredService<AdoClient>();
                await ado.PollClosedAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Falha no poll ADO");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(seconds), stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }
}