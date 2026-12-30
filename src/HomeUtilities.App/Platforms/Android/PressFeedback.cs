using System.Runtime.CompilerServices;
using Android.Content.Res;
using Android.Graphics.Drawables;
using Android.Views;
using AView = Android.Views.View;

namespace HomeUtilities.App.Views;

public static partial class PressFeedback
{
    private static readonly ConditionalWeakTable<AView, Ripple> Ripples = new();

    static partial void Attach(Microsoft.Maui.Controls.View view, object platformView)
    {
        if (platformView is AView native && !Ripples.TryGetValue(native, out _))
        {
            Ripples.Add(native, new Ripple(view, native));
        }
    }

    static partial void RequestFrame(ref Task frame)
    {
        // Posted from the frame callback, so it runs after that frame has been drawn.
        var drawn = new TaskCompletionSource();
        Choreographer.Instance!.PostFrameCallback(new FrameCallback(() =>
            new Android.OS.Handler(Android.OS.Looper.MainLooper!).Post(() => drawn.TrySetResult())));
        frame = Task.WhenAny(drawn.Task, Task.Delay(FrameLimit));
    }

    private sealed class FrameCallback(Action done) : Java.Lang.Object, Choreographer.IFrameCallback
    {
        public void DoFrame(long frameTimeNanos) => done();
    }

    /// <summary>
    /// Drives the pressed state of one view. The gesture handling of MAUI consumes the touch, so the view never presses
    /// itself; this only listens beside it and leaves the result of the touch alone.
    /// </summary>
    private sealed class Ripple
    {
        private readonly Microsoft.Maui.Controls.View _view;
        private readonly AView _native;
        private readonly Java.Lang.Runnable _press;
        private readonly Java.Lang.Runnable _release;
        private float _x;
        private float _y;
        private bool _tracking;

        public Ripple(Microsoft.Maui.Controls.View view, AView native)
        {
            _view = view;
            _native = native;
            _press = new Java.Lang.Runnable(Press);
            _release = new Java.Lang.Runnable(() => _native.Pressed = false);
            native.Touch += OnTouch;
            native.ViewDetachedFromWindow += (_, _) => Cancel();
        }

        private void OnTouch(object? sender, AView.TouchEventArgs e)
        {
            if (e.Event is not { } motion)
            {
                return;
            }

            switch (motion.ActionMasked)
            {
                case MotionEventActions.Down:
                    Cancel();
                    _x = motion.GetX();
                    _y = motion.GetY();
                    _tracking = true;
                    Prepare();
                    // As Android does it: in a scrolling container the press waits, a drag then shows nothing.
                    if (IsInScrollingContainer())
                    {
                        _native.PostDelayed(_press, ViewConfiguration.TapTimeout);
                    }
                    else
                    {
                        Press();
                    }

                    break;
                case MotionEventActions.Move:
                    var slop = ViewConfiguration.Get(_native.Context!)!.ScaledTouchSlop;
                    if (_tracking && (Math.Abs(motion.GetX() - _x) > slop || Math.Abs(motion.GetY() - _y) > slop))
                    {
                        Cancel();
                    }

                    break;
                case MotionEventActions.Up:
                    if (_tracking)
                    {
                        _tracking = false;
                        _native.RemoveCallbacks(_press);
                        Press();
                        _native.PostDelayed(_release, (long)ReleaseHold.TotalMilliseconds);
                    }

                    break;
                case MotionEventActions.Cancel:
                    Cancel();
                    break;
            }
        }

        private void Press()
        {
            _native.DrawableHotspotChanged(_x, _y);
            _native.Pressed = true;
        }

        private void Cancel()
        {
            _tracking = false;
            _native.RemoveCallbacks(_press);
            _native.RemoveCallbacks(_release);
            _native.Pressed = false;
        }

        // Built for every touch: the app theme can change while the view lives.
        private void Prepare()
        {
            // colorControlHighlight of the Material themes, by the theme of the app (which can differ from the system's).
            var dark = Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
            var color = Android.Graphics.Color.Argb(dark ? 0x33 : 0x1F, dark ? 255 : 0, dark ? 255 : 0, dark ? 255 : 0);
            var mask = new GradientDrawable();
            mask.SetColor(Android.Graphics.Color.White);
            mask.SetCornerRadius((float)(CornerRadiusOf(_view) * _native.Resources!.DisplayMetrics!.Density));
            _native.Foreground = new RippleDrawable(ColorStateList.ValueOf(color), null, mask);
        }

        private bool IsInScrollingContainer()
        {
            for (var parent = _native.Parent; parent is ViewGroup group; parent = group.Parent)
            {
                if (group.ShouldDelayChildPressedState())
                {
                    return true;
                }
            }

            return false;
        }
    }
}
