using HomeUtilities.ViewModels;

namespace HomeUtilities.App.Views;

/// <summary>
/// The user guide. As a menu section it opens at the top; pushed with query parameter <c>topic</c> (a
/// <see cref="HelpTopic"/>) it opens at that section, and standard Back returns to the screen.
/// </summary>
public partial class HelpPage : PageBase, IQueryAttributable
{
#if ANDROID
    private static readonly TimeSpan ZoomDelay = TimeSpan.FromMilliseconds(300);
#endif

    private double _width;

    public HelpPage(HelpViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        Browser.HandlerChanged += (_, _) => EnablePinchZoom();
        Browser.SizeChanged += (_, _) => ResetZoomOnNewWidth();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(HelpViewModel.Html))
            {
                ShowHtml(viewModel.Html);
            }
        };
    }

    /// <summary>Two-finger zoom for the help only (Windows WebView2 zooms with Ctrl + wheel on its own).</summary>
    private void EnablePinchZoom()
    {
#if ANDROID
        if (Browser.Handler?.PlatformView is Android.Webkit.WebView webView)
        {
            var settings = webView.Settings;
            settings.SetSupportZoom(true);
            settings.BuiltInZoomControls = true;
            settings.DisplayZoomControls = false;
        }
#endif
    }

    // Android keeps the page scale when the width changes, so after a rotation the text is far too large or too small. That
    // also happens while the section is hidden, and its page is kept (T-061).
    private void ResetZoomOnNewWidth()
    {
        var width = Browser.Width;
        if (width <= 0 || width == _width)
        {
            return;
        }

#if ANDROID
        var changed = _width > 0;
#endif
        _width = width;
#if ANDROID
        if (changed && Browser.Handler?.PlatformView is Android.Webkit.WebView webView)
        {
            // The page has minimum-scale=1, so zooming out far gives the normal size, at the same place in the text. ZoomBy
            // takes factors above 0.01 only; a tenth gets from the largest zoom (maximum-scale=5) below the minimum.
            AfterLayout(webView, () => webView.ZoomBy(0.1f));

            // The zoom can leave the page shifted sideways. It has no sideways scrolling of its own: wide tables scroll in
            // their blocks.
            AfterLayout(webView, () => webView.ScrollTo(0, webView.ScrollY), 2);
        }
#endif
    }

#if ANDROID
    // Delayed: the web view lays the page out for a new width or zoom on its own thread.
    private void AfterLayout(Android.Webkit.WebView webView, Action action, int steps = 1) =>
        Browser.Dispatcher.DispatchDelayed(ZoomDelay * steps, () =>
        {
            // A pushed help page may be closed by now.
            if (ReferenceEquals(Browser.Handler?.PlatformView, webView) && webView.IsAttachedToWindow)
            {
                action();
            }
        });
#endif

    private void ShowHtml(string html) =>
        Browser.Source = html.Length == 0 ? null : new HtmlWebViewSource { Html = html };

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (BindingContext is HelpViewModel viewModel && query.TryGetValue(HelpNavigation.TopicParameter, out var value))
        {
            viewModel.Topic = value switch
            {
                HelpTopic topic => topic,
                string text when Enum.TryParse<HelpTopic>(text, out var parsed) => parsed,
                _ => null,
            };
        }
    }

    private async void OnNavigating(object? sender, WebNavigatingEventArgs e)
    {
        if (BindingContext is HelpViewModel viewModel && e.Url is { } url && viewModel.ShouldIntercept(url))
        {
            e.Cancel = true;
            await viewModel.InterceptAsync(url);
        }
    }
}
