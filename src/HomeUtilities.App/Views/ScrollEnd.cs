namespace HomeUtilities.App.Views;

/// <summary>
/// Android: a kept section page (T-061) that was left scrolled to its very end comes back short of it by the height of the
/// navigation bar: the page is laid out once without that inset, which limits the scroll position. Remembers the scrolled
/// views that were at their end and moves them there again. Does nothing on Windows.
/// </summary>
internal sealed class ScrollEnd
{
#if ANDROID
    // As long as ListScroll waits: the page is laid out with its insets by then.
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(300);

    // More than any navigation bar; the view stops at its end anyway.
    private const float MaximumMissing = 64;

    private readonly List<Android.Views.View> _atEnd = [];
#endif

    /// <summary>Call when the page disappears.</summary>
    public void Remember(PageBase page)
    {
#if ANDROID
        _atEnd.Clear();
        if (page.Handler?.PlatformView is Android.Views.View root)
        {
            Collect(root);
        }
#endif
    }

    /// <summary>Call when the page appears.</summary>
    public void Restore(PageBase page)
    {
#if ANDROID
        if (_atEnd.Count == 0)
        {
            return;
        }

        page.Dispatcher.DispatchDelayed(Delay, () =>
        {
            // Closing a page on top does not move the position, and there ListScroll has its own say.
            if (!page.EnteredFromMenu)
            {
                return;
            }

            foreach (var view in _atEnd.Where(v => v.IsAttachedToWindow && v.CanScrollVertically(1)))
            {
                view.ScrollBy(0, (int)(MaximumMissing * view.Resources!.DisplayMetrics!.Density));
            }
        });
#endif
    }

#if ANDROID
    private void Collect(Android.Views.View view)
    {
        if (view.CanScrollVertically(-1) && !view.CanScrollVertically(1))
        {
            _atEnd.Add(view);
        }

        if (view is Android.Views.ViewGroup group)
        {
            for (var i = 0; i < group.ChildCount; i++)
            {
                if (group.GetChildAt(i) is { } child)
                {
                    Collect(child);
                }
            }
        }
    }
#endif
}
