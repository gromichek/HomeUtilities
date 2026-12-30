using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace HomeUtilities.App.Services.Perf;

/// <summary>
/// Time marks and counters of the timing run (T-066). Nothing is recorded unless <see cref="Watch"/> is set, which only the
/// timing run does; the counters of notifications additionally need <see cref="Counting"/>.
/// </summary>
public static class PerfTrace
{
    private static readonly ConditionalWeakTable<Border, object> Hooked = [];

    public static Stopwatch? Watch { get; set; }

    public static bool Counting { get; set; }

    public static List<(string Name, double Ms)> Marks { get; } = [];

    public static int Arranges { get; set; }

    public static int StrokeShapeNotifications { get; set; }

    public static void Reset(Stopwatch watch)
    {
        Watch = watch;
        Marks.Clear();
        Arranges = 0;
        StrokeShapeNotifications = 0;
    }

    public static void Mark(string name)
    {
        if (Watch is { } watch)
        {
            Marks.Add((name, watch.Elapsed.TotalMilliseconds));
        }
    }

    /// <summary>Called by a page right after <c>InitializeComponent</c>: marks the step and watches its cards.</summary>
    public static void PageBuilt(Page page)
    {
        if (Watch is null)
        {
            return;
        }

        Mark("built");
        page.Loaded += (_, _) => Mark("loaded");
        if (Counting)
        {
            Hook(page);
        }
    }

    /// <summary>Counts the <c>StrokeShape</c> notifications of every border in the tree of <paramref name="root"/>.</summary>
    public static void Hook(IVisualTreeElement root)
    {
        if (root is Border border && !Hooked.TryGetValue(border, out _))
        {
            Hooked.Add(border, border);
            border.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(Border.StrokeShape))
                {
                    StrokeShapeNotifications++;
                }
            };
        }

        foreach (var child in root.GetVisualChildren())
        {
            Hook(child);
        }
    }
}
