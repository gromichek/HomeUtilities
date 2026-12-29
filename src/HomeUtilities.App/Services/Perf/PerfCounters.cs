#if WINDOWS
using System.Data.Common;
using System.Diagnostics;
using HomeUtilities.Data;
using HomeUtilities.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace HomeUtilities.App.Services.Perf;

/// <summary>
/// What a timing run (T-060) counts: SQL commands, database contexts and the loads still running. Created only for a timing
/// run; thread safe.
/// </summary>
public sealed class PerfCounters : DbCommandInterceptor
{
    private int _sql;
    private int _contexts;
    private int _busy;
    private long _lastActivity = Stopwatch.GetTimestamp();

    public int Sql => Volatile.Read(ref _sql);

    public int Contexts => Volatile.Read(ref _contexts);

    /// <summary>Loads and command handlers still running.</summary>
    public int Busy => Volatile.Read(ref _busy);

    /// <summary>Time since the last SQL command, context or end of a load.</summary>
    public TimeSpan Quiet => Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastActivity));

    public static void Register(IServiceCollection services)
    {
        var counters = new PerfCounters();
        services.AddSingleton(counters);
        ViewModelBase.Activity = counters.Track;
        services.ConfigureDbContext<HomeUtilitiesDbContext>(options => options
            .AddInterceptors(counters)
            .LogTo((id, _) => id == CoreEventId.ContextInitialized, _ => counters.ContextOpened()));
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Command();
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Command();
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        Command();
        return result;
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Command();
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        Command();
        return result;
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Command();
        return ValueTask.FromResult(result);
    }

    private void Command()
    {
        Interlocked.Increment(ref _sql);
        Touch();
    }

    private void ContextOpened()
    {
        Interlocked.Increment(ref _contexts);
        Touch();
    }

    private void Touch() => Interlocked.Exchange(ref _lastActivity, Stopwatch.GetTimestamp());

    private IDisposable Track()
    {
        Interlocked.Increment(ref _busy);
        return new Tracked(this);
    }

    private sealed class Tracked(PerfCounters owner) : IDisposable
    {
        private int _done;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _done, 1) == 0)
            {
                owner.Touch();
                Interlocked.Decrement(ref owner._busy);
            }
        }
    }
}
#endif
