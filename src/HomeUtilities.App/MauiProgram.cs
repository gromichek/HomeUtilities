using CommunityToolkit.Maui;
using HomeUtilities.App.Services;
using HomeUtilities.App.Views;
using HomeUtilities.Core;
using HomeUtilities.Core.Abstractions;
using HomeUtilities.Core.Attachments;
using HomeUtilities.Core.Export;
using HomeUtilities.Core.PdfBills;
using HomeUtilities.Data.Backup;
using HomeUtilities.Data;
using HomeUtilities.Core.Reports;
using HomeUtilities.Core.Sync;
using HomeUtilities.Sync.Google;
using HomeUtilities.Import;
using HomeUtilities.ViewModels;
using HomeUtilities.ViewModels.Common;
using Microsoft.Extensions.Logging;
#if WINDOWS
using Microsoft.Maui.LifecycleEvents;
#endif
#if ANDROID
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models.AndroidOption;
#endif

namespace HomeUtilities.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // First of all: the data folder. A refused test mode ends the process here, before anything is read or written.
        var location = AppDataLocation.Current;
        var settings = location.CreateSettingsStore();
        if (location.Language is { } testLanguage)
        {
            settings.SetString(LanguageService.PreferenceKey, testLanguage);
        }

        // Values of the supplier account dialog can be selected by hand (T-065).
        Views.SelectableLabel.Map();

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts => fonts.AddFont("MaterialIconsOutlined-Regular.otf", "MaterialIcons"));

#if ANDROID
        // Bordered text fields instead of the platform underline (UI_GUIDELINES §6).
        FieldBorder.Register();
#endif
#if WINDOWS
        builder.ConfigureLifecycleEvents(events => events.AddWindows(windows =>
            windows.OnWindowCreated(window => HomeUtilities.App.WinUI.WindowCloseGuard.Attach(window))));
#endif

        var tapRouter = new NotificationTapRouter();
        builder.Services.AddSingleton(tapRouter);
#if ANDROID
        var channelTexts = new ResxLocalizer();
        builder
            .UseLocalNotification(config => config.AddAndroid(android => android.AddChannel(new AndroidNotificationChannelRequest
            {
                Id = AndroidNotificationService.ChannelId,
                Name = channelTexts["NotificationChannelName"],
                Description = channelTexts["NotificationChannelDescription"],
                // Pop-up and visible on the lock screen like messages (owner, 2026-11-01: only the sound came).
                Importance = Plugin.LocalNotification.Core.Models.AndroidOption.AndroidImportance.High,
                LockScreenVisibility = Plugin.LocalNotification.Core.Models.AndroidOption.AndroidVisibilityType.Public,
            })));
        Services.ReminderAlarms.DeleteOldChannel(global::Android.App.Application.Context);
        // Subscribed this early so that the tap which started the app is not lost; the router keeps it until the window is ready.
        LocalNotificationCenter.Current.NotificationActionTapped += e =>
        {
            if (e.IsTapped)
            {
                tapRouter.Submit(e.Request.ReturningData);
            }
        };
        builder.Services.AddSingleton<HomeUtilities.ViewModels.INotificationService, AndroidNotificationService>();
#else
        builder.Services.AddSingleton<HomeUtilities.ViewModels.INotificationService, UnavailableNotificationService>();
#endif

        var appPaths = new AppPaths();
        builder.Services.AddSingleton<IAppPaths>(appPaths);
        var errorLog = new FileErrorLog(appPaths.ErrorLogPath);
        GlobalErrorHandlers.Install(errorLog);
        builder.Services.AddSingleton<IErrorLog>(errorLog);
        builder.Services.AddSingleton<IErrorReporter, ErrorReporter>();
        var clock = new SystemClock();
        builder.Services.AddSingleton<IClock>(clock);

        // A staged restore (or wipe) replaces the database file, so it runs before anything can open the database.
        // On Android the newest automatic copy is also kept in its own folder, the only one the system backup carries
        // (Platforms/Android/Resources/xml/*_rules.xml).
        var backupOptions = new BackupOptions(
            appPaths.DatabasePath,
            appPaths.AttachmentsFolder,
            appPaths.RestoreFolder,
            appPaths.BackupsFolder,
            AppInfo.Current.VersionString,
            DeviceInfo.Platform.ToString(),
            DeviceInfo.Platform == DevicePlatform.Android ? appPaths.SystemBackupFolder : null);
        var backup = new BackupService(backupOptions, clock);
        // Off the UI thread: the restore blocks on async file work, which would deadlock on the UI thread.
        var restore = Task.Run(backup.ApplyPendingRestore).GetAwaiter().GetResult();
        if (restore is { Succeeded: false })
        {
            errorLog.Append("Startup restore", restore.Exception ?? new InvalidOperationException(restore.Message));
        }

        builder.Services.AddSingleton(new StartupNotice { RestoreFailure = restore is { Succeeded: false } ? restore.Message : null });
        builder.Services.AddSingleton<IBackupService>(backup);
        builder.Services.AddSingleton<IAutoBackupStorage>(new AutoBackupStorage(backupOptions, backup, clock));
        builder.Services.AddSingleton<IDataExchangeService>(new DataExchangeService(backupOptions, clock, backup));
        builder.Services.AddSingleton<IDatabaseCleaner>(new DatabaseCleaner(backupOptions));
        builder.Services.AddSingleton<IAutoBackupService, AutoBackupService>();
        builder.Services.AddSingleton<IFileSaveService, FileSaveService>();
        builder.Services.AddSingleton<IBackupFileService, BackupFileService>();
        builder.Services.AddSingleton<IAppLifecycle, AppLifecycle>();
        builder.Services.AddSingleton<ILanguageService, LanguageService>();
        builder.Services.AddSingleton<ILocalizer, ResxLocalizer>();
        builder.Services.AddSingleton<IImageProcessor, ImageProcessor>();
        builder.Services.AddHomeUtilitiesData(appPaths.DatabasePath, appPaths.AttachmentsFolder);
        builder.Services.AddSingleton<AppShell>();
#if WINDOWS
        // Timing runs (T-060, test mode only): count SQL commands and database contexts. Normal mode registers nothing.
        if (location.PerfRepeat is not null)
        {
            Services.Perf.PerfCounters.Register(builder.Services);
        }
#endif
        builder.Services.AddSingleton<IThemeService, ThemeService>();
        builder.Services.AddSingleton<LayoutModeService>();
        builder.Services.AddSingleton<ILayoutModeService>(sp => sp.GetRequiredService<LayoutModeService>());
        builder.Services.AddSingleton<HomeUtilities.ViewModels.IAppInfo, AppInfoService>();
        builder.Services.AddSingleton<INavigationService, ShellNavigationService>();
        builder.Services.AddSingleton<IActiveEditorProvider, ShellActiveEditorProvider>();
        builder.Services.AddSingleton<INavigationGuard, NavigationGuard>();
        builder.Services.AddSingleton<ISectionSelectionMemory, SectionSelectionMemory>();
        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<ILauncherService, LauncherService>();
        builder.Services.AddSingleton<IAppAssetReader, AppAssetReader>();
        builder.Services.AddSingleton<IHelpContentService, HelpContentService>();
        builder.Services.AddSingleton<IMediaService, MediaService>();
        builder.Services.AddSingleton<IFileViewer, FileViewer>();
        builder.Services.AddSingleton<IClipboardService, ClipboardService>();
        builder.Services.AddSingleton<SnackbarService>();
        builder.Services.AddSingleton<ISnackbarService>(sp => sp.GetRequiredService<SnackbarService>());
        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton<ReminderSettingsStore>();
        builder.Services.AddSingleton<ReminderScheduler>();
        builder.Services.AddSingleton<NotificationTapHandler>();
        builder.Services.AddTransient<ReminderSettingsViewModel>();
        builder.Services.AddSingleton<ShellViewModel>();
        builder.Services.AddSingleton<ReportFilterState>();
        builder.Services.AddSingleton<IReportWorkbookWriter, ClosedXmlReportWriter>();
        builder.Services.AddSingleton<IExportWorkbookWriter, ClosedXmlExportWriter>();
        builder.Services.AddSingleton<IWorkbookReader, ClosedXmlWorkbookReader>();
        builder.Services.AddSingleton<IPdfTextReader, PdfTextReader>();
        builder.Services.AddTransient<WorkbookExportFlow>();
        builder.Services.AddSingleton<IImportFileService, ImportFileService>();
        builder.Services.AddTransient<ImportWizardViewModel>();
        builder.Services.AddTransient<ImportsViewModel>();
        builder.Services.AddTransient<PdfLayoutsViewModel>();
        builder.Services.AddTransient<PdfTextViewModel>();
        builder.Services.AddTransient<ReportsViewModel>();
        builder.Services.AddTransient<OverviewViewModel>();
        // Sync (T-030): Google account + hidden Drive folder. Client ids come from the embedded secrets.json (absent in CI).
        builder.Services.AddSingleton(TimeProvider.System);
        // Test mode has no cloud: no client ids ("not configured") and a storage that only fails.
        builder.Services.AddSingleton(location.IsTest ? GoogleOAuthOptions.Empty : SyncSecrets.Load());
        builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(30) });
        builder.Services.AddSingleton<GoogleTokenClient>();
        builder.Services.AddSingleton<IUrlOpener, UrlOpener>();
#if WINDOWS
        builder.Services.AddSingleton<ISecretStore, DpapiSecretStore>();
        builder.Services.AddSingleton<ISyncAccountService>(sp => new GoogleDesktopAccountService(
            sp.GetRequiredService<GoogleOAuthOptions>(),
            sp.GetRequiredService<GoogleTokenClient>(),
            sp.GetRequiredService<ISecretStore>(),
            sp.GetRequiredService<IUrlOpener>(),
            sp.GetRequiredService<TimeProvider>(),
            () =>
            {
                var texts = sp.GetRequiredService<ILocalizer>();
                return new LoopbackPage(texts["SyncLoopbackTitle"], texts["SyncLoopbackMessage"]);
            }));
#elif ANDROID
        builder.Services.AddSingleton<ISecretStore, SecureStorageSecretStore>();
        builder.Services.AddSingleton<ISyncAccountService, GoogleAndroidAccountService>();
#endif
        if (location.IsTest)
        {
            builder.Services.AddSingleton<ISyncStorage, BlockedSyncStorage>();
        }
        else
        {
            builder.Services.AddSingleton<ISyncStorage, GoogleDriveStorage>();
        }

        // Data sync (T-031): the engine works on the local database and talks to the cloud only through ISyncStorage.
        builder.Services.AddSingleton<ISyncEngine>(sp => new HomeUtilities.Data.Sync.SyncEngine(
            sp.GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<HomeUtilities.Data.HomeUtilitiesDbContext>>(),
            sp.GetRequiredService<ISyncStorage>(),
            sp.GetRequiredService<HomeUtilities.Core.IClock>(),
            sp.GetRequiredService<HomeUtilities.Core.Abstractions.IDataChangeNotifier>(),
            new HomeUtilities.Data.Sync.SyncOptions(AppInfo.Current.VersionString, AttachmentsFolder: appPaths.AttachmentsFolder),
            (source, error) => sp.GetRequiredService<IErrorLog>().Append(source, error),
            () => sp.GetRequiredService<ISyncAccountService>().State.Email,
            sp.GetRequiredService<ISyncConnectivity>(),
            () => sp.GetRequiredService<SyncSettings>().DownloadOnMobileData));
        builder.Services.AddSingleton<IAttachmentFileSync>(sp => (IAttachmentFileSync)sp.GetRequiredService<ISyncEngine>());
        builder.Services.AddSingleton<ISyncConnectivity, MauiSyncConnectivity>();
        builder.Services.AddSingleton<IUiDispatcher, MauiUiDispatcher>();
        builder.Services.AddSingleton<SyncSettings>();
        builder.Services.AddSingleton<SyncNotifier>();
        builder.Services.AddSingleton<SyncScheduler>();
        builder.Services.AddTransient<SyncSettingsViewModel>();
        builder.Services.AddTransient<DatabaseCleanUpViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();
        builder.Services.AddTransient<HelpViewModel>();
        builder.Services.AddTransient<PropertiesViewModel>();
        builder.Services.AddTransient<PropertyEditViewModel>();
        builder.Services.AddTransient<Func<PropertyEditViewModel>>(sp => () => sp.GetRequiredService<PropertyEditViewModel>());
        builder.Services.AddTransient<SuppliersViewModel>();
        builder.Services.AddTransient<SupplierEditViewModel>();
        builder.Services.AddTransient<Func<SupplierEditViewModel>>(sp => () => sp.GetRequiredService<SupplierEditViewModel>());
        builder.Services.AddTransient<ContractEditViewModel>();
        builder.Services.AddTransient<Func<ContractEditViewModel>>(sp => () => sp.GetRequiredService<ContractEditViewModel>());
        builder.Services.AddTransient<MeterEditViewModel>();
        builder.Services.AddTransient<Func<MeterEditViewModel>>(sp => () => sp.GetRequiredService<MeterEditViewModel>());
        builder.Services.AddTransient<ReadingsViewModel>();
        builder.Services.AddTransient<ChargesViewModel>();
        builder.Services.AddTransient<ReadingHistoryViewModel>();
        builder.Services.AddTransient<Func<ReadingHistoryViewModel>>(sp => () => sp.GetRequiredService<ReadingHistoryViewModel>());
        builder.Services.AddSingleton<QuickPayService>();
        builder.Services.AddSingleton<SupplierAccountOpener>();
        builder.Services.AddSingleton<DeleteUndoSupport>();
        builder.Services.AddSingleton<DraftService>();
        builder.Services.AddSingleton<BillTemplateLauncher>();
        builder.Services.AddSingleton<PrepaymentService>();
        builder.Services.AddSingleton<EqualizedSettlementService>();
        builder.Services.AddTransient<EqualizedSettlementViewModel>();
        builder.Services.AddSingleton<PaymentFilterState>();
        builder.Services.AddSingleton<BillFilterState>();
        builder.Services.AddTransient<BillsViewModel>();
        builder.Services.AddTransient<BillEditViewModel>();
        builder.Services.AddTransient<Func<BillEditViewModel>>(sp => () => sp.GetRequiredService<BillEditViewModel>());
        builder.Services.AddTransient<BillTemplatesViewModel>();
        builder.Services.AddTransient<BillTemplateEditViewModel>();
        builder.Services.AddTransient<Func<BillTemplateEditViewModel>>(sp => () => sp.GetRequiredService<BillTemplateEditViewModel>());
        builder.Services.AddTransient<PaymentsViewModel>();
        builder.Services.AddTransient<PaymentEditViewModel>();
        builder.Services.AddTransient<Func<PaymentEditViewModel>>(sp => () => sp.GetRequiredService<PaymentEditViewModel>());
        builder.Services.AddTransient<CategoriesViewModel>();
        builder.Services.AddTransient<CategoryEditViewModel>();
        builder.Services.AddTransient<Func<CategoryEditViewModel>>(sp => () => sp.GetRequiredService<CategoryEditViewModel>());
        builder.Services.AddTransient<TariffComponentEditViewModel>();
        builder.Services.AddTransient<VatRatesViewModel>();
        builder.Services.AddTransient<VatRateEditViewModel>();
        builder.Services.AddTransient<Func<VatRateEditViewModel>>(sp => () => sp.GetRequiredService<VatRateEditViewModel>());
        // The pages of the menu sections (Overview, Properties, Suppliers, Readings, Charges, Bills, Payments, Reports, Help,
        // Settings) must NOT be registered here (T-061). Shell takes a registered page from this container and throws it away
        // when another section is shown; an unregistered one it creates itself (constructor injection works the same) and
        // keeps. Their view models stay registered. A test checks this file.
        builder.Services.AddTransient<SettingsSectionPage>();
        builder.Services.AddTransient<PropertyEditPage>();
        builder.Services.AddTransient<ContractEditPage>();
        builder.Services.AddTransient<MeterEditPage>();
        builder.Services.AddTransient<EqualizedSettlementPage>();
        builder.Services.AddTransient<ReadingHistoryPage>();
        builder.Services.AddTransient<SupplierEditPage>();
        builder.Services.AddTransient<BillEditPage>();
        builder.Services.AddTransient<BillTemplatesPage>();
        builder.Services.AddTransient<BillTemplateEditPage>();
        builder.Services.AddTransient<PaymentEditPage>();
        builder.Services.AddTransient<CategoriesPage>();
        builder.Services.AddTransient<CategoryEditPage>();
        builder.Services.AddTransient<TariffComponentEditPage>();
        builder.Services.AddTransient<VatRatesPage>();
        builder.Services.AddTransient<VatRateEditPage>();
        builder.Services.AddTransient<ImportWizardPage>();
        builder.Services.AddTransient<ImportsPage>();
        builder.Services.AddTransient<PdfTextPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();
        if (location.FillSampleData || location.FillLargeData)
        {
            FillSampleData(app.Services, errorLog, location.FillLargeData);
        }

        return app;
    }

    // Test mode only (T-059): before the first window, so that the pages show the data at once; nothing happens when there
    // are properties. Off the UI thread, like the restore above.
    private static void FillSampleData(IServiceProvider services, IErrorLog errorLog, bool large)
    {
        try
        {
            Task.Run(async () =>
            {
                await services.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
                if (large)
                {
                    AppDataLocation.Current.DataFilled = await services.GetRequiredService<HomeUtilities.Data.Sample.LargeSampleDataGenerator>().FillAsync();
                }
                else
                {
                    AppDataLocation.Current.DataFilled = await services.GetRequiredService<ISampleDataGenerator>().FillAsync();
                }
            }).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            errorLog.Append("Test sample data", ex);
        }
    }
}
