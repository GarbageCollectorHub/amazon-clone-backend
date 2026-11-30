using System.Data.Common;
using AMZN.Data;
using AMZN.Services.Home;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace AMZN.Tests;

public class DatabaseReadinessTests
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    // Два посетителя открывают дашборд, пока БД ещё не ответила. Они ждут одну попытку
    // подключения; если первый закрыл страницу, второй всё равно получит результат.
    [Fact]
    public async Task CheckAsync_SharesConnectionAttemptAndKeepsItAliveWhenOneVisitorLeaves()
    {
        var opening = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var probe = new ConnectionProbe(ct =>
        {
            opening.TrySetResult();
            return connected.Task.WaitAsync(ct);
        });
        await using var services = CreateServices(probe, new TestClock());
        var readiness = services.GetRequiredService<DatabaseReadinessService>();
        using var firstVisitorCt = new CancellationTokenSource();

        Task<bool> first = readiness.CheckAsync(firstVisitorCt.Token);
        await opening.Task.WaitAsync(WaitTimeout);
        Task<bool> second = readiness.CheckAsync(CancellationToken.None);
        firstVisitorCt.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
        {
            return first;
        });
        Assert.False(second.IsCompleted);
        connected.SetResult();
        Assert.True(await second.WaitAsync(WaitTimeout));
        Assert.Equal(1, probe.OpenAttempts);
    }

    // Пока успешная проверка свежая, новые посетители видят Ready без нового подключения.
    // Через 30 секунд следующий запрос проверяет БД снова; сам таймер ничего не запускает.
    [Fact]
    public async Task CheckAsync_ReusesFreshSuccessUntilAnotherRequestNeedsAConnection()
    {
        var clock = new TestClock();
        var probe = new ConnectionProbe(_ => Task.CompletedTask);
        await using var services = CreateServices(probe, clock);
        var readiness = services.GetRequiredService<DatabaseReadinessService>();

        Assert.True(await readiness.CheckAsync(CancellationToken.None));
        Assert.True(await readiness.CheckAsync(CancellationToken.None));
        Assert.Equal(1, probe.OpenAttempts);

        clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(1, probe.OpenAttempts);
        Assert.True(await readiness.CheckAsync(CancellationToken.None));
        Assert.Equal(2, probe.OpenAttempts);
    }

    // После неудачного подключения повторные клики не запускают новые попытки сразу.
    // Через 5 секунд следующая проверка снова обратится к БД и сможет показать Ready.
    [Fact]
    public async Task CheckAsync_ReusesFailureBrieflyAndAllowsAnotherAttemptAfterwards()
    {
        var clock = new TestClock();
        bool unavailable = true;
        var probe = new ConnectionProbe(_ => unavailable
            ? Task.FromException(new InvalidOperationException("Test database is unavailable."))
            : Task.CompletedTask);
        await using var services = CreateServices(probe, clock);
        var readiness = services.GetRequiredService<DatabaseReadinessService>();

        Assert.False(await readiness.CheckAsync(CancellationToken.None));
        unavailable = false;
        Assert.False(await readiness.CheckAsync(CancellationToken.None));
        Assert.Equal(1, probe.OpenAttempts);

        clock.Advance(TimeSpan.FromSeconds(5));
        Assert.True(await readiness.CheckAsync(CancellationToken.None));
        Assert.Equal(2, probe.OpenAttempts);
    }

    private static ServiceProvider CreateServices(ConnectionProbe probe, TestClock clock)
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<TimeProvider>(clock)
            .AddSingleton<IHostApplicationLifetime, TestLifetime>()
            .AddSingleton<DatabaseReadinessService>()
            .AddDbContext<DataContext>(options =>
                options.UseSqlServer("Server=127.0.0.1,1;Database=ReadinessTest;Connect Timeout=1")
                    .AddInterceptors(probe))
            .BuildServiceProvider();
    }

    private sealed class ConnectionProbe(Func<CancellationToken, Task> open) : DbConnectionInterceptor
    {
        public int OpenAttempts { get; private set; }

        // EF запускает обычный путь открытия соединения. Вместо SQL возвращаем результат теста.
        public override async ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken ct = default)
        {
            OpenAttempts++;
            await open(ct);
            return InterceptionResult.Suppress();
        }
    }

    private sealed class TestClock : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            return _timestamp;
        }

        public void Advance(TimeSpan duration)
        {
            _timestamp += duration.Ticks;
        }
    }

    private sealed class TestLifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => CancellationToken.None;
        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void StopApplication()
        {
            throw new NotSupportedException();
        }
    }
}
