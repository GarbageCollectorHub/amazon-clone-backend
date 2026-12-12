namespace AMZN.Services.Admin;

public class DiscountValidityWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DiscountValidityWorker> _logger;
    private readonly bool _enablePeriodicChecks;

    public DiscountValidityWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<DiscountValidityWorker> logger,
        IConfiguration configuration)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _enablePeriodicChecks = configuration.GetValue<bool>("Discounts:EnablePeriodicChecks");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<AdminDiscountService>().CheckDiscountsValidityAsync();
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Failed to update discounts");
            }
        }
        while (_enablePeriodicChecks && await timer.WaitForNextTickAsync(stoppingToken));
    }
}
