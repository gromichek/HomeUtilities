namespace HomeUtilities.ViewModels;

public interface ILanguageService
{
    IReadOnlyList<string> SupportedLanguages { get; }

    string CurrentLanguage { get; }

    /// <summary>
    /// Saves the choice, applies the language and then sends <see cref="LanguageChangedMessage"/>. The App does the last two in a
    /// callback posted to the UI thread (T-063), so they can happen after this method has returned.
    /// </summary>
    void SetLanguage(string code);
}
