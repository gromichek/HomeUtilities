namespace HomeUtilities.App.Views;

/// <summary>
/// The pressed state of a row, card or text that is tapped as a whole (T-067): <c>views:PressFeedback.Enabled="True"</c>
/// next to its <c>TapGestureRecognizer</c>. Android shows the ripple of the theme, Windows the light hover and pressed
/// state of list items. It only draws: the tap, scrolling and the buttons inside the row stay as they are.
/// </summary>
public static partial class PressFeedback
{
    /// <summary>How long the pressed state stays after the finger or button is released, so that a short tap is seen.</summary>
    private static readonly TimeSpan ReleaseHold = TimeSpan.FromMilliseconds(150);

    /// <summary>The longest wait for a frame; a window that does not draw (minimized) must not hold a tap back.</summary>
    private static readonly TimeSpan FrameLimit = TimeSpan.FromMilliseconds(30);

    public static readonly BindableProperty EnabledProperty = BindableProperty.CreateAttached(
        "Enabled", typeof(bool), typeof(PressFeedback), false, propertyChanged: OnEnabledChanged);

    public static bool GetEnabled(BindableObject view) => (bool)view.GetValue(EnabledProperty);

    public static void SetEnabled(BindableObject view, bool value) => view.SetValue(EnabledProperty, value);

    /// <summary>
    /// Completes when the platform has had one frame to show the pressed state. Awaited once before the work that keeps
    /// the UI thread busy (opening an editor or a page).
    /// Android only. Windows draws the pressed state when the button or finger goes down, before the tap is raised, and
    /// must not wait: once the tap is handled the page's scroll view moves the focus to its first field, and Back then
    /// scrolls there instead of staying where the row was.
    /// </summary>
    public static Task NextFrameAsync()
    {
        var frame = Task.CompletedTask;
        RequestFrame(ref frame);
        return frame;
    }

    static partial void RequestFrame(ref Task frame);

    static partial void Attach(View view, object platformView);

    private static void OnEnabledChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is not View view || newValue is not true)
        {
            return;
        }

        view.HandlerChanged += OnHandlerChanged;
        if (view.Handler?.PlatformView is { } platformView)
        {
            Attach(view, platformView);
        }
    }

    private static void OnHandlerChanged(object? sender, EventArgs e)
    {
        if (sender is View { Handler.PlatformView: { } platformView } view)
        {
            Attach(view, platformView);
        }
    }

    /// <summary>The corner radius of a rounded card or field, 0 for everything else.</summary>
    private static double CornerRadiusOf(View view) =>
        view is Border { StrokeShape: Microsoft.Maui.Controls.Shapes.RoundRectangle shape } ? shape.CornerRadius.TopLeft : 0;
}
