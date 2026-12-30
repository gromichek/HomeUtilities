using System.Runtime.CompilerServices;

namespace HomeUtilities.ViewModels;

/// <summary>
/// The common step of every tap that reads an editor before showing it (T-067): the platform first gets one frame to
/// show the pressed row, then the editor is read, then shown. A second tap while this runs does nothing.
/// </summary>
public static class EditorOpening
{
    private static readonly ConditionalWeakTable<INavigationService, NavigationGate> Gates = [];

    /// <summary>
    /// Reads the editor on the thread pool, so the UI thread stays free while it is read (T-066b). The editor is not bound
    /// to any view yet. Off unless the app sets it.
    /// </summary>
    public static bool ReadOffThread { get; set; }

    /// <param name="navigation">The navigation service of the app; one opening at a time per service.</param>
    /// <param name="load">Creates and reads the editor.</param>
    /// <param name="show">Navigates to it.</param>
    public static Task OpenEditorAsync(this INavigationService navigation, Func<Task> load, Func<Task> show)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(show);

        return Gates.GetValue(navigation, _ => new NavigationGate()).TryRunAsync(async () =>
        {
            await navigation.ShowPressedAsync();
            if (ReadOffThread)
            {
                var screen = navigation.CurrentScreen;
                await Task.Run(load);
                // The user went back or elsewhere while the data was read: the editor is not wanted any more.
                if (!ReferenceEquals(screen, navigation.CurrentScreen))
                {
                    return;
                }
            }
            else
            {
                await load();
            }

            await show();
        });
    }
}
