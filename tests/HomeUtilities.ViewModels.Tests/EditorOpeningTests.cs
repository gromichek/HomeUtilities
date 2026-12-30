namespace HomeUtilities.ViewModels.Tests;

public sealed class EditorOpeningTests
{
    private readonly List<string> _log = [];

    [Fact]
    public async Task The_pressed_state_comes_before_the_load_and_the_load_before_the_navigation()
    {
        var navigation = new Navigation(_log);

        await navigation.OpenEditorAsync(Step("load"), Step("navigate"));

        Assert.Equal(["pressed", "load", "navigate"], _log);
    }

    [Fact]
    public async Task A_double_tap_opens_one_editor()
    {
        var frame = new TaskCompletionSource();
        var navigation = new Navigation(_log) { Frame = frame.Task };

        var first = navigation.OpenEditorAsync(Step("load"), Step("navigate"));
        var second = navigation.OpenEditorAsync(Step("load"), Step("navigate"));
        frame.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(["pressed", "load", "navigate"], _log);
    }

    [Fact]
    public async Task An_error_in_the_load_frees_the_row_again()
    {
        var navigation = new Navigation(_log);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => navigation.OpenEditorAsync(() => throw new InvalidOperationException(), Step("navigate")));
        await navigation.OpenEditorAsync(Step("load"), Step("navigate"));

        Assert.Equal(["pressed", "pressed", "load", "navigate"], _log);
    }

    private Func<Task> Step(string name) => () =>
    {
        _log.Add(name);
        return Task.CompletedTask;
    };

    private sealed class Navigation(List<string> log) : INavigationService
    {
        public Task Frame { get; init; } = Task.CompletedTask;

        public Task ShowPressedAsync()
        {
            log.Add("pressed");
            return Frame;
        }

        public Task GoToAsync(string route, IReadOnlyDictionary<string, object>? parameters = null) => Task.CompletedTask;

        public Task GoBackAsync() => Task.CompletedTask;

        public bool IsShowing(object viewModel) => false;
    }
}
