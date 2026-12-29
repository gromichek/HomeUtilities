using CommunityToolkit.Mvvm.Messaging;
using HomeUtilities.ViewModels;

namespace HomeUtilities.App.Views;

public partial class TestModeTitleBar : TitleBar
{
    private readonly Window _window;
    private readonly ILocalizer _localizer;
    private readonly string _folder;

    private TestModeTitleBar(Window window, ILocalizer localizer, string folder)
    {
        _window = window;
        _localizer = localizer;
        _folder = folder;
        InitializeComponent();
        RefreshTexts();
        WeakReferenceMessenger.Default.Register<TestModeTitleBar, LanguageChangedMessage>(this, (bar, _) => bar.RefreshTexts());
    }

    /// <summary>Marks the window as a test window: its title and a strip with the test folder.</summary>
    public static void Attach(Window window, ILocalizer localizer, string folder) =>
        window.TitleBar = new TestModeTitleBar(window, localizer, folder);

    private void RefreshTexts()
    {
        var title = _localizer.Get("TestModeWindowTitle", "HomeUtilities");
        _window.Title = title;
        Title = title;
        Strip.Text = _localizer.Get("TestModeStrip", _folder);
    }
}
