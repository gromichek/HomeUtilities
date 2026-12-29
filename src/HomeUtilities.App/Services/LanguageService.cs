using System.Globalization;
using CommunityToolkit.Mvvm.Messaging;
using HomeUtilities.ViewModels;

namespace HomeUtilities.App.Services;

public sealed class LanguageService : ILanguageService
{
    public const string PreferenceKey = "language";

    private readonly ISettingsStore _settings;

    public LanguageService(ISettingsStore settings)
    {
        _settings = settings;
        var saved = settings.GetString(PreferenceKey) ?? string.Empty;
        CurrentLanguage = SupportedLanguages.Contains(saved) ? saved : DetectSystemLanguage();
        Apply(CurrentLanguage);
    }

    public IReadOnlyList<string> SupportedLanguages { get; } = ["en", "ru"];

    public string CurrentLanguage { get; private set; }

    public void SetLanguage(string code)
    {
        if (!SupportedLanguages.Contains(code))
        {
            throw new ArgumentException($"Unsupported language '{code}'.", nameof(code));
        }

        CurrentLanguage = code;
        _settings.SetString(PreferenceKey, code);
        ApplyOnUiThread();
    }

    // The culture of a thread belongs to the running async flow (T-063): set here directly, it is dropped again when the
    // calling command ends, and the UI thread keeps the old language. A callback posted to the UI thread without the flow of
    // the caller changes the culture of the thread itself, so everything started from it later has it too. The message goes
    // out only then, so the view models read the new texts. Not MainThread.BeginInvokeOnMainThread: on the UI thread it runs
    // the action inline, still inside the caller's flow.
    private void ApplyOnUiThread()
    {
        var dispatcher = Application.Current?.Dispatcher
            ?? throw new InvalidOperationException("The language can be changed only while the app runs.");
        using (ExecutionContext.SuppressFlow())
        {
            dispatcher.Dispatch(() =>
            {
                Apply(CurrentLanguage);
                WeakReferenceMessenger.Default.Send(new LanguageChangedMessage(CurrentLanguage));
            });
        }
    }

    private static string DetectSystemLanguage() =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? "ru" : "en";

    private static void Apply(string code)
    {
        var culture = new CultureInfo(code);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }
}
