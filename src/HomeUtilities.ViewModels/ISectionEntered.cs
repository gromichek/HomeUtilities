namespace HomeUtilities.ViewModels;

/// <summary>
/// A section view model that is told when the user comes to its section from another one. Its page is kept (T-061), so
/// input that must not outlive a visit is reset here. Not called when a page pushed inside the section is closed.
/// </summary>
public interface ISectionEntered
{
    void OnSectionEntered();
}
