using AMZN.Data;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Services.Home;

public sealed class DatabaseReadinessService
{
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(65);
    private static readonly TimeSpan ReadyCacheDuration = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan UnavailableCacheDuration = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly TimeProvider _clock;
    private readonly ILogger<DatabaseReadinessService> _logger;
    private readonly object _sync = new();
    private Task<ReadinessResult>? _check;

    public DatabaseReadinessService(
        IServiceScopeFactory scopeFactory,
        IHostApplicationLifetime lifetime,
        TimeProvider clock,
        ILogger<DatabaseReadinessService> logger)
    {
        _scopeFactory = scopeFactory;
        _lifetime = lifetime;
        _clock = clock;
        _logger = logger;
    }

    public async Task<bool> CheckAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        Task<ReadinessResult> check;
        lock (_sync)
        {
            if (_check is null || ShouldCheckAgain(_check))
                _check = CheckConnectionAsync();

            check = _check;
        }

        // Если посетитель уйдёт со страницы, остальные продолжат ждать ту же проверку БД.
        ReadinessResult result = await check.WaitAsync(ct);
        return result.IsReady;
    }

    private bool ShouldCheckAgain(Task<ReadinessResult> check)
    {
        if (!check.IsCompleted)
            return false;

        if (!check.IsCompletedSuccessfully)
            return true;

        ReadinessResult result = check.Result;
        TimeSpan duration = result.IsReady ? ReadyCacheDuration : UnavailableCacheDuration;
        return _clock.GetElapsedTime(result.CheckedAt) >= duration;
    }

    private async Task<ReadinessResult> CheckConnectionAsync()
    {
        using var timeout = new CancellationTokenSource(CheckTimeout, _clock);
        using var checkCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            timeout.Token, _lifetime.ApplicationStopping);

        try
        {
            // Подключение к Azure SQL запускает пробуждение базы. Используем настроенные повторы
            // приложения и закрываем соединение вместе с контекстом, не читая таблицы.
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<DataContext>();
                await db.Database.OpenConnectionAsync(checkCancellation.Token);
            }

            return new ReadinessResult(true, _clock.GetTimestamp());
        }
        catch (OperationCanceledException) when (_lifetime.ApplicationStopping.IsCancellationRequested)
        {
            // При остановке приложения проверка больше не нужна.
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "The database readiness check did not succeed");
        }

        return new ReadinessResult(false, _clock.GetTimestamp());
    }

    private readonly record struct ReadinessResult(bool IsReady, long CheckedAt);
}
