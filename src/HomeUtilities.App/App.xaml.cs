using Microsoft.Extensions.DependencyInjection;
using HomeUtilities.App.Services;
using HomeUtilities.ViewModels;

namespace HomeUtilities.App;

public partial class App : Application
{
    private readonly IServiceProvider _services;
    private readonly LayoutModeService _layoutModeService;

    // AppShell is resolved lazily in CreateWindow: its XAML uses StaticResource colours from App.xaml,
    // which exist only after InitializeComponent() has run. Injecting AppShell into this constructor
    // would build it too early and fail with "StaticResource not found".
    // ILanguageService is requested here only so that it is created (and applies the saved language to
    // CurrentCulture/CurrentUICulture) before any page or the Shell reads localized texts.
    public App(
        IServiceProvider services,
        ILanguageService languageService,
        LayoutModeService layoutModeService,
        IThemeService themeService,
        IErrorReporter errorReporter,
        IErrorLog errorLog,
        HomeUtilities.Core.Abstractions.IDataChangeNotifier dataChanges,
        HomeUtilities.Core.IClock clock)
    {
        _ = languageService.CurrentLanguage;
        ViewModelBase.ErrorReporter = errorReporter;
        // Timing lines only in test mode; the error log of the real app holds errors only (owner 2026-12-29).
        PerformanceLog.Sink = AppDataLocation.Current.IsTest ? errorLog : null;
        ViewModelBase.DataChanges = dataChanges;
        ViewModelBase.GateClock = clock;
        PerformanceLog.AppStarted = ProcessStart();
        EditorOpening.ReadOffThread = true;
        InitializeComponent();
        _services = services;
        _layoutModeService = layoutModeService;
        themeService.Set(themeService.Current);
    }

    // Cold start is measured from the start of the process (T-028b).
    private static DateTimeOffset ProcessStart()
    {
        try
        {
            return new DateTimeOffset(System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime());
        }
        catch (Exception)
        {
            return DateTimeOffset.UtcNow;
        }
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        PerformanceLog.FirstWindowCreated ??= DateTimeOffset.UtcNow; // only the first window counts for the start-up measurement
        var window = new Window(_services.GetRequiredService<AppShell>());
        _layoutModeService.Attach(window);
        var location = AppDataLocation.Current;
        if (location.IsTest)
        {
            Views.TestModeTitleBar.Attach(window, _services.GetRequiredService<ILocalizer>(), location.TestFolder);
        }

        ShowRestoreFailureOnce(window);
        StartReminders(window);
        StartAutomaticBackup(window);
        StartSync(window);
#if WINDOWS
        if (location.PerfRepeat is { } repeat)
        {
            Services.Perf.PerfRunner.Start(window, _services, location.TestFolder!, repeat);
        }
#endif
        return window;
    }

    // Resolved here (not in the constructor): the scheduler reads localized texts and listens to data changes from now on.
    // On start and on resume the notifications are rescheduled; when the app is left, a change that still waits for the
    // debounce is handed to the system at once; a tap that started the app is opened once the window exists.
    private void StartReminders(Window window)
    {
        var scheduler = _services.GetRequiredService<ReminderScheduler>();
        var router = _services.GetRequiredService<NotificationTapRouter>();
        var tapHandler = _services.GetRequiredService<NotificationTapHandler>();
        var errorLog = _services.GetRequiredService<IErrorLog>();
        _ = _services.GetRequiredService<SyncNotifier>(); // subscribes to the engine: messages and the "cloud replaced" question
        var justCreated = false;

        void Refresh(ReminderRescheduleReason reason) => _ = Task.Run(async () =>
        {
            try
            {
                scheduler.RequestReschedule(reason);
                await scheduler.ShowStartSummaryAsync();
            }
            catch (Exception ex)
            {
                errorLog.Append("Reminders on start", ex);
            }
        });

        // Android stops the activity (and may end the process) soon after the app is left: no waiting for the debounce.
        void Flush() => _ = Task.Run(scheduler.FlushAsync);

        window.Created += (_, _) =>
        {
            justCreated = true;
            Dispatcher.Dispatch(() => router.Attach(tapHandler.OpenAsync));
            Refresh(ReminderRescheduleReason.Start);
        };
        window.Resumed += (_, _) =>
        {
            // The first Resumed follows Created: the start run is already requested.
            if (justCreated)
            {
                justCreated = false;
                return;
            }

            Refresh(ReminderRescheduleReason.Resume);
        };
        window.Deactivated += (_, _) => Flush();
        window.Stopped += (_, _) => Flush();
    }

    // The regular automatic backup runs in the background a few seconds after the first screen is shown, so it never delays the
    // start. It waits for the database (migration) and makes a copy only if the interval has elapsed and data changed.
    private void StartAutomaticBackup(Window window)
    {
        var backups = _services.GetRequiredService<IAutoBackupService>();
        window.Created += (_, _) => _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            await backups.RunIfDueAsync();
        });
    }

    // Data sync (T-031): nothing runs in the background. A run starts a few seconds after the first screen, on resume, shortly
    // after a saved change (debounced in the scheduler) and when the app is left with a change still waiting.
    private void StartSync(Window window)
    {
        // Test mode (T-059) never syncs, also when a restored backup says that sync is on.
        if (AppDataLocation.Current.IsTest)
        {
            return;
        }

        var scheduler = _services.GetRequiredService<SyncScheduler>();
        var account = _services.GetRequiredService<HomeUtilities.Core.Sync.ISyncAccountService>();
        var errorLog = _services.GetRequiredService<IErrorLog>();
        _ = _services.GetRequiredService<SyncNotifier>(); // subscribes to the engine: messages and the "cloud replaced" question
        var justCreated = false;
        window.Created += (_, _) =>
        {
            justCreated = true;
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3));
                    await account.InitializeAsync();
                    await scheduler.StartAsync();
                }
                catch (Exception ex)
                {
                    errorLog.Append("Sync start", ex);
                }
            });
        };
        window.Resumed += (_, _) =>
        {
            if (justCreated)
            {
                justCreated = false;
                return;
            }

            _ = Task.Run(() => scheduler.ResumeAsync());
        };
        window.Activated += (_, _) => scheduler.NotifyForeground();
        window.Deactivated += (_, _) => _ = Task.Run(() => scheduler.FlushAsync());
        window.Stopped += (_, _) => _ = Task.Run(() => scheduler.FlushAsync());
    }

    // A failed startup restore is reported once, when the first page is on screen.
    private void ShowRestoreFailureOnce(Window window)
    {
        if (_services.GetRequiredService<StartupNotice>().RestoreFailure is not { } reason)
        {
            return;
        }

        var localizer = _services.GetRequiredService<ILocalizer>();
        var dialogs = _services.GetRequiredService<IDialogService>();
        window.Created += (_, _) => Dispatcher.Dispatch(async () =>
        {
            try
            {
                await dialogs.AlertAsync(localizer["BackupRestoreTitle"], localizer.Get("BackupRestoreFailed", reason));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Showing the restore failure failed: {ex}");
            }
        });
    }
}
