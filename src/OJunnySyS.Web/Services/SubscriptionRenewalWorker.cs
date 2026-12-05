using OJunnySyS.Application.Services;

namespace OJunnySyS.Web.Services;

/// <summary>Creates upcoming subscription invoices and advances overdue contracts without handling card data.</summary>
public sealed class SubscriptionRenewalWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<SubscriptionRenewalWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ProcessOnceAsync(stoppingToken);
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await ProcessOnceAsync(stoppingToken);
    }

    private async Task ProcessOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var billing = scope.ServiceProvider.GetRequiredService<TenantSubscriptionBillingService>();
            await billing.ProcessRenewalsAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudieron procesar las renovaciones de suscripción.");
        }
    }
}
