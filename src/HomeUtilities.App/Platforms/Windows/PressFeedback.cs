using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace HomeUtilities.App.Views;

public static partial class PressFeedback
{
    private static readonly ConditionalWeakTable<FrameworkElement, Overlay> Overlays = new();

    static partial void Attach(View view, object platformView)
    {
        if (platformView is FrameworkElement element && !Overlays.TryGetValue(element, out _))
        {
            Overlays.Add(element, new Overlay(view, element));
        }
    }

    /// <summary>A translucent layer above the content of one element; it exists only while hovered or pressed.</summary>
    private sealed class Overlay
    {
        private readonly View _view;
        private readonly FrameworkElement _element;
        private SpriteVisual? _visual;
        private CompositionRoundedRectangleGeometry? _shape;
        private Microsoft.UI.Dispatching.DispatcherQueueTimer? _release;
        private bool _hover;
        private bool _pressed;
        private bool _down;

        public Overlay(View view, FrameworkElement element)
        {
            _view = view;
            _element = element;

            element.Loaded += (_, _) =>
            {
                // A panel without a background is not hit in its empty area: the whole row has to take the tap.
                if (element is Panel { Background: null } panel)
                {
                    panel.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
                }
            };
            element.PointerEntered += OnEntered;
            element.PointerPressed += OnPressed;
        }

        private bool _wired;

        // What is only needed once something is drawn is subscribed at the first hover or press: a page has many rows (T-066).
        private void Wire()
        {
            if (_wired)
            {
                return;
            }

            _wired = true;
            // Leaving the page (Back returns to it later) must not leave a row highlighted.
            _element.Unloaded += (_, _) => Reset();
            _element.SizeChanged += (_, _) => Resize();
            _element.PointerExited += OnExited;
            _element.PointerReleased += OnReleased;
            _element.PointerCanceled += OnLost;
            _element.PointerCaptureLost += OnLost;
        }

        private void OnEntered(object sender, PointerRoutedEventArgs e)
        {
            Wire();
            if (e.Pointer.PointerDeviceType != PointerDeviceType.Touch)
            {
                _hover = true;
                Update();
            }
        }

        private void OnExited(object sender, PointerRoutedEventArgs e)
        {
            _hover = false;
            if (_down)
            {
                _down = false;
                _pressed = false;
            }

            Update();
        }

        private void OnPressed(object sender, PointerRoutedEventArgs e)
        {
            Wire();
            var point = e.GetCurrentPoint(_element);
            if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse && !point.Properties.IsLeftButtonPressed)
            {
                return;
            }

            _release?.Stop();
            _down = true;
            _pressed = true;
            Update();
        }

        private void OnReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_down)
            {
                return;
            }

            _down = false;
            if (_release is null)
            {
                _release = _element.DispatcherQueue.CreateTimer();
                _release.Interval = ReleaseHold;
                _release.IsRepeating = false;
                _release.Tick += (_, _) =>
                {
                    _pressed = false;
                    Update();
                };
            }

            _release.Start();
        }

        // A drag that scrolls takes the pointer away: no lasting pressed state.
        private void OnLost(object sender, PointerRoutedEventArgs e)
        {
            if (_down)
            {
                _down = false;
                _pressed = false;
                Update();
            }
        }

        private void Reset()
        {
            _release?.Stop();
            _hover = false;
            _pressed = false;
            _down = false;
            Update();
        }

        private void Update()
        {
            if (!_hover && !_pressed)
            {
                if (_visual is not null)
                {
                    ElementCompositionPreview.SetElementChildVisual(_element, null);
                    _visual.Dispose();
                    _visual = null;
                    _shape = null;
                }

                return;
            }

            if (_visual is null)
            {
                var compositor = ElementCompositionPreview.GetElementVisual(_element).Compositor;
                _shape = compositor.CreateRoundedRectangleGeometry();
                _shape.CornerRadius = new Vector2((float)CornerRadiusOf(_view));
                _visual = compositor.CreateSpriteVisual();
                _visual.Clip = compositor.CreateGeometricClip(_shape);
                Resize();
                ElementCompositionPreview.SetElementChildVisual(_element, _visual);
            }

            var dark = _element.ActualTheme == ElementTheme.Dark;
            var alpha = (byte)(_pressed ? (dark ? 0x26 : 0x1F) : (dark ? 0x12 : 0x0D));
            var tone = (byte)(dark ? 0xFF : 0x00);
            _visual.Brush = _visual.Compositor.CreateColorBrush(Windows.UI.Color.FromArgb(alpha, tone, tone, tone));
        }

        private void Resize()
        {
            if (_visual is not null && _shape is not null)
            {
                _visual.Size = _element.ActualSize;
                _shape.Size = _element.ActualSize;
            }
        }
    }
}
