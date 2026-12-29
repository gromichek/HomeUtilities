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
        Apply(code);
        _settings.SetString(PreferenceKey, code);
        WeakReferenceMessenger.Default.Send(new LanguageChangedMessage(code));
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
