namespace HomeUtilities.App.Views;

/// <summary>
/// A block of an editor that is usually hidden (T-066): its views are created when it is first needed. That happens while the
/// binding is applied, so the block is complete before the page is shown.
/// </summary>
[ContentProperty(nameof(ContentTemplate))]
public sealed class Deferred : ContentView
{
    public static readonly BindableProperty IsNeededProperty = BindableProperty.Create(
        nameof(IsNeeded), typeof(bool), typeof(Deferred), false, propertyChanged: (view, _, _) => ((Deferred)view).Apply());

    public static readonly BindableProperty ContentTemplateProperty = BindableProperty.Create(
        nameof(ContentTemplate), typeof(DataTemplate), typeof(Deferred), propertyChanged: (view, _, _) => ((Deferred)view).Apply());

    public Deferred()
    {
        // As a card in a row of the editor grid: not stretched to the height of its neighbour.
        VerticalOptions = LayoutOptions.Start;
    }

    public bool IsNeeded
    {
        get => (bool)GetValue(IsNeededProperty);
        set => SetValue(IsNeededProperty, value);
    }

    public DataTemplate? ContentTemplate
    {
        get => (DataTemplate?)GetValue(ContentTemplateProperty);
        set => SetValue(ContentTemplateProperty, value);
    }

    private void Apply()
    {
        IsVisible = IsNeeded;
        if (Content is null && ContentTemplate is not null && IsNeeded)
        {
            Content = (View)ContentTemplate.CreateContent();
        }
    }
}
