using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using HomeUtilities.Core.TestMode;
using HomeUtilities.ViewModels;

namespace HomeUtilities.App.Services;

/// <summary>
/// The one answer to "where is my data" (T-059). Normally the platform folders; on Windows, with the environment variable
/// <c>HOMEUTILITIES_TEST_DATA</c>, everything is kept in that folder. Decided on first use; a value that must not be used
/// ends the process. In test mode <see cref="FileSystem"/> and <see cref="Preferences"/> must not be touched: they create
/// the real data folder.
/// </summary>
public sealed class AppDataLocation
{
    private const string FolderVariable = "HOMEUTILITIES_TEST_DATA";
    private const string SampleVariable = "HOMEUTILITIES_TEST_SAMPLE";
    private const string LanguageVariable = "HOMEUTILITIES_TEST_LANGUAGE";
    private const string PerfVariable = "HOMEUTILITIES_TEST_PERF";

    // scripts/run-test-app.ps1 deletes only a folder that holds this file.
    private const string MarkerFileName = ".homeutilities-test-data";

    private static readonly Lazy<AppDataLocation> Resolved = new(Resolve);

    private AppDataLocation(string? testFolder) => TestFolder = testFolder;

    public static AppDataLocation Current => Resolved.Value;

    /// <summary>The test folder; null in normal mode.</summary>
    public string? TestFolder { get; }

    [MemberNotNullWhen(true, nameof(TestFolder))]
    public bool IsTest => TestFolder is not null;

    public string DataDirectory => IsTest ? Path.Combine(TestFolder, "data") : FileSystem.AppDataDirectory;

    public string CacheDirectory => IsTest ? Path.Combine(TestFolder, "cache") : FileSystem.CacheDirectory;

    /// <summary>The parent of the fallback folder for saved files (Windows).</summary>
    public string DocumentsDirectory =>
        IsTest ? Path.Combine(TestFolder, "documents") : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    /// <summary>Test mode only: fill an empty database with sample data at start.</summary>
    public bool FillSampleData => IsTest && Environment.GetEnvironmentVariable(SampleVariable) == "1";

    /// <summary>Test mode only: fill an empty database with the large data set for timing runs (T-060).</summary>
    public bool FillLargeData => IsTest && Environment.GetEnvironmentVariable(SampleVariable) == "large";

    /// <summary>A timing run (T-060): how often each step is run; null when nothing is measured, always in normal mode.</summary>
    public int? PerfRepeat => PerfRule.Repeat(IsTest ? DataModeKind.Test : DataModeKind.Normal, Environment.GetEnvironmentVariable(PerfVariable));

    /// <summary>Test mode only: the language asked for, or null.</summary>
    public string? Language => IsTest && Environment.GetEnvironmentVariable(LanguageVariable) is "en" or "ru"
        ? Environment.GetEnvironmentVariable(LanguageVariable)
        : null;

    /// <summary>Set when the test data was created in this run.</summary>
    public bool DataFilled { get; set; }

    public ISettingsStore CreateSettingsStore() =>
        IsTest ? new JsonSettingsStore(Path.Combine(TestFolder, "preferences.json")) : new PreferencesSettingsStore();

    private static AppDataLocation Resolve()
    {
#if WINDOWS
        var mode = TestModeRule.Decide(Environment.GetEnvironmentVariable(FolderVariable), IsTestOnlyBuild(), RealAppFolder());
        if (mode.Kind == DataModeKind.Refuse)
        {
            Refuse(mode.Reason ?? "unknown reason");
        }

        if (mode.Folder is not { } folder)
        {
            return new AppDataLocation(null);
        }

        try
        {
            Prepare(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Refuse($"the test folder '{folder}' cannot be used: {ex.Message}");
        }

        return new AppDataLocation(folder);
#else
        return new AppDataLocation(null);
#endif
    }

#if WINDOWS
    // The marker is written only into a folder that is new (or empty), so that -Reset can never delete other files.
    private static void Prepare(string folder)
    {
        var isNew = !Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any();
        Directory.CreateDirectory(folder);
        if (isNew)
        {
            File.WriteAllText(Path.Combine(folder, MarkerFileName), "HomeUtilities test data. Safe to delete.");
        }

        foreach (var name in new[] { "data", "cache", "documents" })
        {
            Directory.CreateDirectory(Path.Combine(folder, name));
        }

        // The help page's browser would otherwise keep its profile next to the program.
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", Path.Combine(folder, "webview2"));
    }

    private static bool IsTestOnlyBuild() =>
        typeof(AppDataLocation).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Any(a => a.Key == "TestOnlyBuild");

    // %LocalAppData%\<publisher>\<package>: the parent of MAUI's Data, Cache and Settings folders of an unpackaged app,
    // built the same way as MAUI does, but without creating anything.
    private static string RealAppFolder()
    {
        var assembly = Assembly.GetEntryAssembly() ?? typeof(AppDataLocation).Assembly;
        var metadata = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToList();
        string? Read(string name) => metadata.FirstOrDefault(a => a.Key == "Microsoft.Maui.ApplicationModel.AppInfo." + name)?.Value;
        static string Clean(string name) => string.Join("_", name.Split(Path.GetInvalidFileNameChars()));

        var publisher = Read("PublisherName") ?? assembly.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company ?? string.Empty;
        var package = Read("PackageName") ?? assembly.GetCustomAttribute<AssemblyTitleAttribute>()?.Title ?? string.Empty;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Clean(publisher), Clean(package));
    }

    // No window yet and no access to the real data: say why and end the process.
    [DoesNotReturn]
    private static void Refuse(string reason)
    {
        var message = $"{DateTimeOffset.Now:u} HomeUtilities refused to start: {reason}.";
        try
        {
            Console.Error.WriteLine(message);
            File.AppendAllText(Path.Combine(Path.GetTempPath(), "homeutilities-test-refused.log"), message + Environment.NewLine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"Reporting the refusal failed: {ex}");
        }

        Environment.Exit(2);
        throw new InvalidOperationException(message); // not reached
    }
#endif
}
