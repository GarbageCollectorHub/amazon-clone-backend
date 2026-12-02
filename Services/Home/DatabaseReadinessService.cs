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

    public async Task<DatabaseStatus> CheckAsync(CancellationToken ct)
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
        if (result.IsReady)
            return new DatabaseStatus(true, 0);

        // Пока ошибка хранится в кеше, новый запрос вернёт её без подключения к БД.
        // Округляем оставшееся время вверх, чтобы не разрешить повтор слишком рано.
        int retryAfterSeconds = Math.Max(0, (int)Math.Ceiling(GetRemainingCacheTime(result).TotalSeconds));
        return new DatabaseStatus(false, retryAfterSeconds);
    }

    private bool ShouldCheckAgain(Task<ReadinessResult> check)
    {
        if (!check.IsCompleted)
            return false;

        if (!check.IsCompletedSuccessfully)
            return true;

        return GetRemainingCacheTime(check.Result) <= TimeSpan.Zero;
    }

    private TimeSpan GetRemainingCacheTime(ReadinessResult result)
    {
        TimeSpan duration = result.IsReady ? ReadyCacheDuration : UnavailableCacheDuration;
        return duration - _clock.GetElapsedTime(result.CheckedAt);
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

    public readonly record struct DatabaseStatus(bool IsReady, int RetryAfterSeconds);

    private readonly record struct ReadinessResult(bool IsReady, long CheckedAt);
}
