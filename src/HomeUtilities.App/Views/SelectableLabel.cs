namespace HomeUtilities.App.Views;

/// <summary>
/// A wrapping label whose text can be selected and copied by hand where the platform allows it (MAUI's Label cannot). The
/// mapping is set once in <c>MauiProgram</c>.
/// </summary>
public sealed class SelectableLabel : Label
{
    public static void Map() =>
        Microsoft.Maui.Handlers.LabelHandler.Mapper.AppendToMapping(nameof(SelectableLabel), (handler, view) =>
        {
            if (view is not SelectableLabel)
            {
                return;
            }

#if ANDROID
            handler.PlatformView.SetTextIsSelectable(true);
#elif WINDOWS
            handler.PlatformView.IsTextSelectionEnabled = true;
#endif
        });
}
