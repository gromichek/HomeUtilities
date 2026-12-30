using HomeUtilities.App.Services.Perf;
using HomeUtilities.ViewModels;

namespace HomeUtilities.App.Services;

public sealed class ShellNavigationService : INavigationService
{
    private static readonly HashSet<string> SectionRoutes =
    [
        Routes.Overview, Routes.Properties, Routes.Suppliers, Routes.Readings, Routes.Charges, Routes.Bills, Routes.Payments, Routes.Reports, Routes.Help, Routes.Settings,
    ];

    private readonly NavigationGate _pushGate = new();

    public async Task GoToAsync(string route, IReadOnlyDictionary<string, object>? parameters = null)
    {
        if (SectionRoutes.Contains(route))
        {
            await ShowPressedAsync();
            PerfTrace.Mark("navigate");
            await Shell.Current.GoToAsync($"//{route}");
            return;
        }

        // A quick double tap must not push the same page twice.
        await _pushGate.TryRunAsync(async () =>
        {
            // The pressed row is drawn before the new page is built. An editor that was read first had its frame before
            // the read (EditorOpening).
            if (parameters?.ContainsKey(HomeUtilities.ViewModels.Common.EditorNavigation.EditorParameter) != true)
            {
                await ShowPressedAsync();
            }

            PerfTrace.Mark("navigate");
            await (parameters is null
                ? Shell.Current.GoToAsync(route)
                : Shell.Current.GoToAsync(route, new Dictionary<string, object>(parameters)));
            PerfTrace.Mark("navigated");
        });
    }

    public Task ShowPressedAsync() => Views.PressFeedback.NextFrameAsync();

    public Task GoBackAsync() => Shell.Current.GoToAsync("..");

    public object? CurrentScreen => Shell.Current?.CurrentPage;

    public bool IsShowing(object viewModel) => ReferenceEquals(Shell.Current?.CurrentPage?.BindingContext, viewModel);
}
