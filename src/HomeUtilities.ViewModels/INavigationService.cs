namespace HomeUtilities.ViewModels;

public interface INavigationService
{
    Task GoToAsync(string route, IReadOnlyDictionary<string, object>? parameters = null);

    Task GoBackAsync();

    /// <summary>
    /// Completes when the pressed state of the tapped row is on the screen (one frame); see <see cref="EditorOpening"/>.
    /// </summary>
    Task ShowPressedAsync() => Task.CompletedTask;

    /// <summary>True if the page currently on top of the navigation stack is bound to <paramref name="viewModel"/>.</summary>
    bool IsShowing(object viewModel);
}
