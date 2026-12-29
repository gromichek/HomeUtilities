using HomeUtilities.Core.Domain;
using Microsoft.Maui.Controls.Shapes;

namespace HomeUtilities.App.Views;

/// <summary>
/// The coloured dot of a kind of meter (colours <c>Meter{Resource}Light/Dark</c>). Decoration only: the kind is always written
/// next to it or heads the list it is in, so it is hidden from screen readers.
/// </summary>
public sealed class MeterResourceDot : Border
{
    public static readonly BindableProperty ResourceProperty = BindableProperty.Create(
        nameof(Resource),
        typeof(MeterResource),
        typeof(MeterResourceDot),
        MeterResource.ColdWater,
        propertyChanged: (bindable, _, _) => ((MeterResourceDot)bindable).ApplyColor());

    public MeterResourceDot()
    {
        WidthRequest = 12;
        HeightRequest = 12;
        StrokeThickness = 0;
        StrokeShape = new RoundRectangle { CornerRadius = 6 };
        AutomationProperties.SetIsInAccessibleTree(this, false);
        ApplyColor();
    }

    public MeterResource Resource
    {
        get => (MeterResource)GetValue(ResourceProperty);
        set => SetValue(ResourceProperty, value);
    }

    private void ApplyColor()
    {
        if (Application.Current?.Resources is { } resources
            && resources.TryGetValue($"Meter{Resource}Light", out var light) && light is Color lightColor
            && resources.TryGetValue($"Meter{Resource}Dark", out var dark) && dark is Color darkColor)
        {
            this.SetAppThemeColor(BackgroundColorProperty, lightColor, darkColor);
        }
    }
}
