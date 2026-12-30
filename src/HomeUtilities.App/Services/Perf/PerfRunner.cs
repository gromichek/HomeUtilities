#if WINDOWS
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using HomeUtilities.App.Views;
using HomeUtilities.Core.TestMode;
using HomeUtilities.Data;
using HomeUtilities.ViewModels;
using HomeUtilities.ViewModels.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;

namespace HomeUtilities.App.Services.Perf;

/// <summary>
/// The timing run (T-060, test mode only): after the first screen the app itself goes through the scenarios with the same
/// commands the screens use, writes <c>perf\&lt;time&gt;.json</c> and <c>.md</c> into the test folder and quits.
/// </summary>
public sealed class PerfRunner
{
    private static readonly TimeSpan RunLimit = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan StepLimit = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(400);

    // Longer than the delay of the automatic backup after the start (App.StartAutomaticBackup).
    private static readonly TimeSpan StartupSettle = TimeSpan.FromSeconds(10);

    private readonly Window _window;
    private readonly IServiceProvider _services;
    private readonly PerfCounters _counters;
    private readonly INavigationService _navigation;
    private readonly string _folder;
    private readonly int _repeat;
    private readonly object _lock = new();
    private readonly List<KeyValuePair<string, string>> _details = [];
    private readonly List<(string Name, List<PerfSample> Samples, string? Error)> _steps = [];
    private readonly DateTime _startedAt = DateTime.Now;
    private UiHeartbeat? _heartbeat;
    private Timer? _watchdog;
    private double? _startupMs;
    private string? _commandError;
    private bool _written;
    private readonly List<string> _traces = [];
    private string _lastTrace = string.Empty;

    private PerfRunner(Window window, IServiceProvider services, string folder, int repeat)
    {
        _window = window;
        _services = services;
        _counters = services.GetRequiredService<PerfCounters>();
        _navigation = services.GetRequiredService<INavigationService>();
        _folder = folder;
        _repeat = repeat;
    }

    public static void Start(Window window, IServiceProvider services, string testFolder, int repeat)
    {
        var runner = new PerfRunner(window, services, testFolder, repeat);
        window.Created += (_, _) => window.Dispatcher.Dispatch(async () => await runner.RunAsync());
    }

    private async Task RunAsync()
    {
        var exitCode = 1;
        try
        {
            _watchdog = new Timer(_ => GiveUp(), null, RunLimit, Timeout.InfiniteTimeSpan);
            _heartbeat = new UiHeartbeat(DispatcherQueue.GetForCurrentThread());

            // A failed command must not open a dialog that nobody closes.
            ViewModelBase.ErrorReporter = new Recorder(this, _services.GetRequiredService<IErrorLog>());

            PerfTrace.Counting = Environment.GetEnvironmentVariable("HOMEUTILITIES_TEST_TRACE") == "1";
            await UntilAsync(() => Current is OverviewPage { IsLoaded: true, BindingContext: OverviewViewModel { IsLoaded: true } } && _counters.Busy == 0);
            await TwoFramesAsync();
            using (var process = Process.GetCurrentProcess())
            {
                _startupMs = (DateTime.Now - process.StartTime).TotalMilliseconds;
            }

            if (PerfTrace.Counting && Shell.Current is { } shell)
            {
                shell.DescendantAdded += (_, e) =>
                {
                    if (e.Element is IVisualTreeElement element)
                    {
                        PerfTrace.Hook(element);
                    }
                };
            }

            await Task.Delay(StartupSettle);
            var ids = await ReadDetailsAsync();
            await RunStepsAsync(ids);
            exitCode = Write(null) ? 1 : 0;
        }
        catch (Exception ex)
        {
            _services.GetRequiredService<IErrorLog>().Append("Timing run", ex);
            Write($"{ex.GetType().Name}: {ex.Message}");
        }

        _heartbeat?.Dispose();
        Environment.Exit(exitCode);
    }

    // The thread pool: the UI thread may be what hangs.
    private void GiveUp()
    {
        try
        {
            Write($"The run did not finish within {RunLimit.TotalMinutes:0} minutes.");
        }
        finally
        {
            Environment.Exit(3);
        }
    }

    // ---- Scenarios -------------------------------------------------------------------------------------------------

    private sealed record Ids(Guid Flat, Guid BusyContract, Guid EqualizedProperty, Guid EqualizedContract, Guid Bill, Guid Payment, Guid MeterProperty, Guid Meter);

    private async Task RunStepsAsync(Ids ids)
    {
        await SectionAsync("Overview (back to it)", Routes.Overview, page => page is OverviewPage);
        await SectionAsync("Bills", Routes.Bills, page => page is BillsPage);
        await SectionAsync("Payments", Routes.Payments, page => page is PaymentsPage);
        await SectionAsync("Readings", Routes.Readings, page => page is ReadingsPage);
        await ChargesAsync();
        await SectionAsync("Reports", Routes.Reports, page => page is ReportsPage);
        await SectionAsync("Properties", Routes.Properties, page => page is PropertiesPage);

        await ChildEditorAsync("Contract with most bills", ids.Flat, vm => vm.OpenContractCommand.ExecuteAsync(ids.BusyContract), page => page is ContractEditPage);
        await ChildEditorAsync("Equalized contract", ids.EqualizedProperty, vm => vm.OpenContractCommand.ExecuteAsync(ids.EqualizedContract), page => page is ContractEditPage);
        await ListEditorAsync<BillsViewModel, BillEditViewModel>("Bill with lines", Routes.Bills, vm => vm.SelectCommand.ExecuteAsync(ids.Bill), page => page is BillEditPage);
        await ListEditorAsync<PaymentsViewModel, PaymentEditViewModel>("Payment", Routes.Payments, vm => vm.SelectCommand.ExecuteAsync(ids.Payment), page => page is PaymentEditPage);
        await ChildEditorAsync("Meter", ids.MeterProperty, vm => vm.OpenMeterCommand.ExecuteAsync(ids.Meter), page => page is MeterEditPage);

        // Last: a save changes the data version, so the screens after it would reload.
        await SaveBillAsync("Save a bill unchanged, back to the list", ids.Bill, changeComment: false);
        await SaveBillAsync("Save a changed comment, back to the list", ids.Bill, changeComment: true);
    }

    private Task SectionAsync(string name, string route, Func<Page, bool> isPage) => StepAsync(name, async _ =>
    {
        await GoAsync(Routes.Settings, page => page is SettingsPage);
        return await MeasureAsync(() => _navigation.GoToAsync(route), isPage);
    });

    private async Task ChargesAsync()
    {
        var next = new List<PerfSample>();
        string? nextError = null;
        await StepAsync("Charges", async _ =>
        {
            await GoAsync(Routes.Settings, page => page is SettingsPage);
            var sample = await MeasureAsync(() => _navigation.GoToAsync(Routes.Charges), page => page is ChargesPage);
            try
            {
                var charges = Model<ChargesViewModel>();
                next.Add(await MeasureAsync(() => charges.NextMonthCommand.ExecuteAsync(null), page => page is ChargesPage));
                await MeasureAsync(() => charges.PreviousMonthCommand.ExecuteAsync(null), page => page is ChargesPage);
            }
            catch (Exception ex)
            {
                nextError = ex.Message;
            }

            return sample;
        });

        lock (_lock)
        {
            _steps.Add(("Charges, next month", next, nextError));
        }
    }

    // A contract or a meter is opened from its property, as on the screen.
    private Task ChildEditorAsync(string name, Guid property, Func<PropertyEditViewModel, Task> open, Func<Page, bool> isPage) => StepAsync(name, async _ =>
    {
        await GoAsync(Routes.Settings, page => page is SettingsPage);
        await GoAsync(Routes.Properties, page => page is PropertiesPage);
        var list = Model<PropertiesViewModel>();
        await MeasureAsync(() => list.SelectCommand.ExecuteAsync(property), page => page is PropertyEditPage);
        var editor = Model<PropertyEditViewModel>();
        return await MeasureAsync(() => open(editor), isPage);
    });

    private Task ListEditorAsync<TList, TEditor>(string name, string route, Func<TList, Task> open, Func<Page, bool> isPage)
        where TList : ViewModelBase
        where TEditor : PaneEditorViewModel => StepAsync(name, async run =>
    {
        await GoAsync(Routes.Settings, page => page is SettingsPage);
        await GoAsync(route, page => page.BindingContext is TList);
        var list = Model<TList>();
        var sample = await MeasureAsync(() => open(list), isPage);
        _ = Model<TEditor>(); // the editor really is on screen
        return sample;
    });

    private Task SaveBillAsync(string name, Guid bill, bool changeComment) => StepAsync(name, async run =>
    {
        await GoAsync(Routes.Settings, page => page is SettingsPage);
        await GoAsync(Routes.Bills, page => page is BillsPage);
        var list = Model<BillsViewModel>();
        await MeasureAsync(() => list.SelectCommand.ExecuteAsync(bill), page => page is BillEditPage);
        var editor = Model<BillEditViewModel>();
        if (changeComment)
        {
            editor.Notes = string.Create(CultureInfo.InvariantCulture, $"Timing run {_startedAt:yyyy-MM-dd HH:mm:ss} #{run + 1}");
        }

        return await MeasureAsync(
            async () =>
            {
                await editor.SaveCommand.ExecuteAsync(null);
                if (editor.HasErrors)
                {
                    throw new InvalidOperationException("The bill was not saved: " + string.Join("; ", editor.Errors.Values));
                }

                await editor.CancelCommand.ExecuteAsync(null);
            },
            page => page is BillsPage);
    });

    // ---- Measuring ---------------------------------------------------------------------------------------------------

    // A failed step keeps the runs it has and records why; the run goes on from the Settings section.
    private async Task StepAsync(string name, Func<int, Task<PerfSample>> run)
    {
        var samples = new List<PerfSample>();
        var index = _steps.Count;
        lock (_lock)
        {
            _steps.Add((name, samples, null));
        }

        for (var i = 0; i < _repeat; i++)
        {
            try
            {
                var sample = await run(i);
                lock (_lock)
                {
                    samples.Add(sample);
                    _traces.Add(string.Create(CultureInfo.InvariantCulture, $"{name}\t{i + 1}\t{_lastTrace}"));
                }
            }
            catch (Exception ex)
            {
                _services.GetRequiredService<IErrorLog>().Append($"Timing run: {name}", ex);
                lock (_lock)
                {
                    _steps[index] = (name, samples, $"run {i + 1}: {ex.Message}");
                }

                try
                {
                    await GoAsync(Routes.Settings, page => page is SettingsPage);
                }
                catch (Exception recovery)
                {
                    _services.GetRequiredService<IErrorLog>().Append("Timing run: recovery", recovery);
                }

                return;
            }
        }
    }

    private Task<PerfSample> GoAsync(string route, Func<Page, bool> isPage) => MeasureAsync(() => _navigation.GoToAsync(route), isPage);

    private async Task<PerfSample> MeasureAsync(Func<Task> action, Func<Page, bool> isPage)
    {
        var heartbeat = _heartbeat!;
        _commandError = null;
        heartbeat.Reset();
        var sql = _counters.Sql;
        var contexts = _counters.Contexts;
        var watch = Stopwatch.StartNew();
        var tap = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;
        PerfTrace.Reset(watch);

        await action().WaitAsync(StepLimit);
        double ready;
        while (true)
        {
            await UntilAsync(() => _counters.Busy == 0 && Current is { IsLoaded: true } page && isPage(page));
            await TwoFramesAsync();
            if (_counters.Busy != 0)
            {
                continue;
            }

            ready = watch.Elapsed.TotalMilliseconds;
            PerfTrace.Mark("ready");

            // Work that is started late belongs to the step: wait until nothing happens any more.
            while (_counters.Busy == 0 && (_counters.Quiet < Quiet || heartbeat.SinceBlock < Quiet))
            {
                await Task.Delay(20);
            }

            if (_counters.Busy == 0)
            {
                break;
            }
        }

        if (_commandError is { } error)
        {
            throw new InvalidOperationException(error);
        }

        _lastTrace = Trace(tap, ready);
        return new PerfSample(Math.Round(ready, 1), Math.Round(heartbeat.LongestMs, 1), _counters.Sql - sql, _counters.Contexts - contexts);
    }

    // The marks of the last measured action; with counting on, also what its page consists of.
    private static string Trace(double tap, double ready)
    {
        var marks = string.Join(";", PerfTrace.Marks.Select(m => string.Create(CultureInfo.InvariantCulture, $"{m.Name}={m.Ms:0.0}")));
        var line = string.Create(CultureInfo.InvariantCulture, $"{tap:0.000}\t{ready:0.0}\t{marks}");
        if (PerfTrace.Counting && Current is { } page)
        {
            var (elements, hidden, borders, shapes) = (0, 0, 0, new HashSet<object>(ReferenceEqualityComparer.Instance));
            void Walk(IVisualTreeElement element, bool isHidden)
            {
                isHidden |= element is VisualElement { IsVisible: false };
                elements++;
                hidden += isHidden ? 1 : 0;
                if (element is Border border)
                {
                    borders++;
                    if (border.StrokeShape is { } shape)
                    {
                        shapes.Add(shape);
                    }
                }

                foreach (var child in element.GetVisualChildren())
                {
                    Walk(child, isHidden);
                }
            }

            Walk(page, false);
            var notifications = PerfTrace.StrokeShapeNotifications;
            line += string.Create(
                CultureInfo.InvariantCulture,
                $"\tarranges={PerfTrace.Arranges};shapeNotifications={PerfTrace.StrokeShapeNotifications};elements={elements};hidden={hidden};borders={borders};shapes={shapes.Count}");
        }

        return line;
    }

    private static Page? Current => Shell.Current?.CurrentPage;

    private static T Model<T>()
        where T : class =>
        Current?.BindingContext as T
            ?? throw new InvalidOperationException($"The page on screen is {Current?.GetType().Name}, not the one of {typeof(T).Name}.");

    private static async Task UntilAsync(Func<bool> done)
    {
        var watch = Stopwatch.StartNew();
        while (!done())
        {
            if (watch.Elapsed > StepLimit)
            {
                throw new TimeoutException($"Not ready after {StepLimit.TotalSeconds:0} s (page {Current?.GetType().Name}).");
            }

            await Task.Delay(5);
        }
    }

    private static async Task TwoFramesAsync()
    {
        var done = new TaskCompletionSource();
        var frames = 0;
        void OnRendering(object? sender, object e)
        {
            if (++frames == 2)
            {
                done.TrySetResult();
            }
        }

        CompositionTarget.Rendering += OnRendering;
        try
        {
            // A minimized window renders nothing: go on after a while.
            await Task.WhenAny(done.Task, Task.Delay(1000));
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    // ---- Result --------------------------------------------------------------------------------------------------------

    private async Task<Ids> ReadDetailsAsync()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<HomeUtilitiesDbContext>>();
        var scale = (_window.Handler?.PlatformView as Microsoft.UI.Xaml.Window)?.Content?.XamlRoot?.RasterizationScale;
        var assembly = typeof(PerfRunner).Assembly;

        void Add(string name, FormattableString value) => _details.Add(new(name, FormattableString.Invariant(value)));

        Add("App version", $"{AppInfo.Current.VersionString}");
        Add("Commit", $"{Environment.GetEnvironmentVariable("HOMEUTILITIES_TEST_COMMIT") ?? "unknown"}");
        Add("Build configuration", $"{assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "unknown"}");
        if (Environment.GetEnvironmentVariable("HOMEUTILITIES_TEST_LABEL") is { Length: > 0 } label)
        {
            Add("Label", $"{label}");
        }

        Add("Repeat", $"{_repeat}");
        Add("Window", $"{_window.Width:0} x {_window.Height:0}");
        Add("Display scale", $"{scale:0.##}");
        Add("Data filled in this run", $"{(AppDataLocation.Current.DataFilled ? "yes (the start time includes it)" : "no")}");

        var ids = await Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync();
            Add("Rows", $"{await db.Properties.CountAsync()} properties, {await db.Contracts.CountAsync()} contracts, {await db.Bills.CountAsync()} bills, {await db.BillLines.CountAsync()} bill lines, {await db.Payments.CountAsync()} payments, {await db.Meters.CountAsync()} meters, {await db.MeterReadings.CountAsync()} readings, {await db.TariffRates.CountAsync()} tariff rates");

            var contracts = await db.Contracts.AsNoTracking().ToListAsync();
            var billCounts = await db.Bills.Where(b => b.ContractId != null).GroupBy(b => b.ContractId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
            int BillsOf(Guid id) => billCounts.FirstOrDefault(c => c.Key == id)?.Count ?? 0;
            var equalized = contracts.First(c => c.BillingMode == Core.Domain.BillingMode.Equalized);
            var busiest = contracts.Where(c => c.Id != equalized.Id).OrderByDescending(c => BillsOf(c.Id)).ThenBy(c => c.CustomerNumber).First();

            var bills = await db.Bills.AsNoTracking().Where(b => b.Lines.Count > 0 && b.ContractId != null).ToListAsync();
            var bill = bills.OrderByDescending(b => b.Period.FirstDay).ThenBy(b => b.Number).First();
            var payments = await db.Payments.AsNoTracking().ToListAsync();
            var payment = payments.OrderByDescending(p => p.PaidOn).ThenBy(p => p.Reference).First();
            var meters = await db.Meters.AsNoTracking().Include(m => m.Registers).ThenInclude(r => r.Readings).ToListAsync();
            var meter = meters.OrderByDescending(m => m.Registers.Sum(r => r.Readings.Count)).ThenBy(m => m.SerialNumber).First();

            return new Ids(busiest.PropertyId, busiest.Id, equalized.PropertyId, equalized.Id, bill.Id, payment.Id, meter.PropertyId, meter.Id);
        });
        return ids;
    }

    /// <summary>Writes the result once; returns whether the run failed.</summary>
    private bool Write(string? runError)
    {
        lock (_lock)
        {
            if (_written)
            {
                return true;
            }

            _written = true;
            var steps = _steps.Select(s => new PerfStep(s.Name, [.. s.Samples], s.Error)).ToList();
            if (runError is not null)
            {
                steps.Add(new PerfStep("The run", [], runError));
            }

            var report = new PerfReport([.. _details], _startupMs is { } ms ? Math.Round(ms, 1) : null, steps);
            var folder = Path.Combine(_folder, "perf");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, _startedAt.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture));
            File.WriteAllText(path + ".json", JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllText(path + ".md", report.ToMarkdown());
            File.WriteAllLines(path + ".trace.tsv", _traces);
            return report.Failed;
        }
    }

    private sealed class Recorder(PerfRunner runner, IErrorLog log) : IErrorReporter
    {
        public Task ReportAsync(string source, Exception exception)
        {
            log.Append(source, exception);
            runner._commandError = $"{source}: {exception.GetType().Name}: {exception.Message}";
            return Task.CompletedTask;
        }
    }
}
#endif
