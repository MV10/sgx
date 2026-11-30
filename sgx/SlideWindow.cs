using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using AvGrid = Avalonia.Controls.Grid;

namespace sgx;

// One borderless window that renders a single grid's slideshow. It holds the
// visible image plus the pre-loaded previous and next images so that advancing
// is an instant swap. Keyboard, mouse-button, and wheel input are forwarded to
// the PlaybackController.

public class SlideWindow : Window, ISlideView
{
    private readonly Grid _grid;
    private readonly PlaybackController _controller;

    private readonly Image _image;
    private readonly OutlinedText _caption;   // file caption, toggled by the file key
    private readonly OutlinedText _identify;  // large grid number, flashed by the identify key

    // One slot per role (visible / prev / next). A slot owns its bitmap: a
    // bitmap lives in exactly one slot, moves between slots on advance, and
    // is disposed when it leaves the three-slot window or the window closes.
    // Decoding runs on a worker thread so large images never stall the UI
    // thread; generation counters let stale decode results be discarded.
    private sealed class Slot
    {
        public string Path = string.Empty;
        public Bitmap? Bitmap;
        public int Generation;
        public int PendingGeneration = -1;
    }

    private readonly Slot _visible = new();
    private readonly Slot _prev = new();
    private readonly Slot _next = new();
    private int _generations;

    private bool _closed;
    private DispatcherTimer? _identifyTimer;

    public SlideWindow(Grid grid, PlaybackController controller, Screens screens)
    {
        _grid = grid;
        _controller = controller;

        WindowDecorations = WindowDecorations.None;
        Background = Brushes.Black;
        ShowInTaskbar = false;
        CanResize = false;
        Focusable = true;
        // Topmost lets the borderless window sit over panels/taskbars at the exact
        // requested position; otherwise a window manager may push it down to clear a
        // panel (moving the requested area partly off-screen).
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Icon = new WindowIcon(
            AssetLoader.Open(new Uri("avares://sgx/Assets/app-icon.png")));

        // Grid definitions are in physical pixels; window size is in device
        // independent units, so convert by the target screen's scaling.
        var scale = ScreenScaleAt(screens, grid.X, grid.Y);
        Position = new PixelPoint(grid.X, grid.Y);
        Width = grid.W / scale;
        Height = grid.H / scale;

        _image = new Image
        {
            Stretch = StretchFor(grid.ResizeMode),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        var captionLocation = Config.FileInfoLocation;
        var captionMargin = captionLocation == FileInfoLocation.Center ? 0.0 : 12.0;

        // Cap the caption to the window width so it only trims when the text
        // actually overflows. Filename trims at the tail; Pathname trims at the
        // head so the more important trailing file name stays visible.
        var captionMaxWidth = Math.Max(0, Width - 2 * captionMargin);
        var captionTrimming = Config.FileInfoType == FileInfoType.Filename
            ? TextTrimming.CharacterEllipsis
            : TextTrimming.PrefixCharacterEllipsis;

        _caption = new OutlinedText(string.Empty, Config.FileInfoSize, CaptionThickness(Config.FileInfoSize),
            captionTrimming, captionMaxWidth)
        {
            IsVisible = false,
            // Center is centered like the identification number; Top and Bottom
            // are left-aligned.
            HorizontalAlignment = captionLocation == FileInfoLocation.Center
                ? HorizontalAlignment.Center
                : HorizontalAlignment.Left,
            VerticalAlignment = captionLocation switch
            {
                FileInfoLocation.Top => VerticalAlignment.Top,
                FileInfoLocation.Center => VerticalAlignment.Center,
                _ => VerticalAlignment.Bottom
            },
            Margin = new Thickness(captionMargin)
        };

        _identify = new OutlinedText(grid.Id.ToString(), fontSize: 96, thickness: 3)
        {
            IsVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        Content = new AvGrid { Children = { _image, _caption, _identify } };

        KeyDown += OnKeyDown;
        PointerPressed += OnPointerPressed;
        PointerWheelChanged += OnPointerWheel;

        Opened += OnOpened;
        Closed += OnClosed;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        // A window manager may move a borderless window to clear a panel or
        // taskbar, pushing part of the requested area off-screen. Reassert the
        // requested position shortly after the window is mapped so the grid
        // occupies its exact configured rectangle.
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Position = new PixelPoint(_grid.X, _grid.Y);
        };
        timer.Start();
    }

    // ISlideView

    public void SetVisible(string pathname) { Acquire(_visible, pathname); DecodeMissing(); }

    public void SetPrev(string pathname) { Acquire(_prev, pathname); DecodeMissing(); }

    public void SetNext(string pathname) { Acquire(_next, pathname); DecodeMissing(); }

    public void Advance(int direction, string pathname)
    {
        // Rotate the slot contents; the bitmap leaving the three-slot window
        // (the old prev on forward, the old next on backward) is disposed.
        if (direction == +1)
        {
            var dropped = _prev.Bitmap;
            Transfer(_prev, _visible);
            Transfer(_visible, _next);
            Acquire(_next, pathname);
            dropped?.Dispose();
        }
        else if (direction == -1)
        {
            var dropped = _next.Bitmap;
            Transfer(_next, _visible);
            Transfer(_visible, _prev);
            Acquire(_prev, pathname);
            dropped?.Dispose();
        }
        else return;

        _image.Source = _visible.Bitmap;
        UpdateCaption();
        DecodeMissing();
    }

    // Moves a slot's content to another slot (ownership transfers; the
    // source slot is left empty for its next Acquire).
    private static void Transfer(Slot dst, Slot src)
    {
        dst.Path = src.Path;
        dst.Bitmap = src.Bitmap;
        dst.Generation = src.Generation;
        dst.PendingGeneration = src.PendingGeneration;

        src.Path = string.Empty;
        src.Bitmap = null;
        src.PendingGeneration = -1;
    }

    // Sets a slot's path, keeping the existing bitmap when it is already the
    // bitmap for that path; otherwise the bitmap is (re)decoded async.
    private void Acquire(Slot slot, string pathname)
    {
        slot.Generation = ++_generations;
        if (string.Equals(slot.Path, pathname, StringComparison.Ordinal) && slot.Bitmap != null)
        {
            slot.PendingGeneration = slot.Generation;
            return;
        }

        slot.Path = pathname;
        slot.Bitmap = null;
        slot.PendingGeneration = -1;
    }

    private void DecodeMissing()
    {
        TryDecode(_visible);
        TryDecode(_prev);
        TryDecode(_next);
    }

    private void TryDecode(Slot slot)
    {
        if (_closed || slot.Bitmap != null || slot.Path.Length == 0) return;
        if (slot.PendingGeneration == slot.Generation) return; // decode already pending

        slot.PendingGeneration = slot.Generation;
        _ = DecodeAsync(slot, slot.Path, slot.Generation);
    }

    private async Task DecodeAsync(Slot slot, string pathname, int generation)
    {
        var bitmap = await Task.Run(() => Load(pathname));

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            // The slot was reassigned or the window closed while decoding.
            if (_closed || slot.Generation != generation)
            {
                bitmap?.Dispose();
                return;
            }

            slot.Bitmap = bitmap;
            if (slot == _visible) _image.Source = bitmap;
        });
    }

    // Overlays

    public void ToggleCaption() => _caption.IsVisible = !_caption.IsVisible;

    public void FlashIdentify(TimeSpan duration)
    {
        _identify.IsVisible = true;
        _identifyTimer?.Stop();
        _identifyTimer = new DispatcherTimer { Interval = duration };
        _identifyTimer.Tick += (_, _) =>
        {
            _identify.IsVisible = false;
            _identifyTimer?.Stop();
            _identifyTimer = null;
        };
        _identifyTimer.Start();
    }

    // Input forwarding

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        _controller.OnKey(e.Key, e.KeySymbol);
        e.Handled = true;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var props = e.GetCurrentPoint(this).Properties;
        Console.WriteLine($"sgx: press grid={_grid.Id} L={props.IsLeftButtonPressed} M={props.IsMiddleButtonPressed} R={props.IsRightButtonPressed}");
        if (props.IsLeftButtonPressed) _controller.OnPointerButton(_grid.Id, previous: true);
        else if (props.IsRightButtonPressed) _controller.OnPointerButton(_grid.Id, previous: false);
        else if (props.IsMiddleButtonPressed) _controller.OnPointerSelect(_grid.Id);
    }

    private void OnPointerWheel(object? sender, PointerWheelEventArgs e)
    {
        _controller.OnWheel(_grid.Id, e.Delta.Y);
    }

    // Helpers

    private void OnClosed(object? sender, EventArgs e)
    {
        _closed = true;
        _identifyTimer?.Stop();
        _identifyTimer = null;
        foreach (var slot in new[] { _visible, _prev, _next })
        {
            slot.Bitmap?.Dispose();
            slot.Bitmap = null;
            slot.Path = string.Empty;
        }
    }

    private void UpdateCaption()
    {
        if (string.IsNullOrEmpty(_visible.Path))
        {
            _caption.Text = string.Empty;
            return;
        }

        _caption.Text = Config.FileInfoType == FileInfoType.Filename
            ? Path.GetFileName(_visible.Path)
            : _visible.Path;
    }

    private static Bitmap? Load(string pathname)
    {
        try
        {
            return new Bitmap(pathname);
        }
        catch
        {
            return null;
        }
    }

    // Outline thickness scales with the caption size so larger text keeps a
    // proportionate border; ~1.5 at the default size of 20.
    private static double CaptionThickness(double fontSize) => Math.Max(1.5, fontSize / 13.0);

    private static Stretch StretchFor(GridResizeMode mode) => mode switch
    {
        GridResizeMode.StretchToFit => Stretch.Fill,
        GridResizeMode.NoResize => Stretch.None,
        _ => Stretch.Uniform
    };

    private static double ScreenScaleAt(Screens screens, int x, int y)
    {
        var point = new PixelPoint(x, y);
        var screen = screens.All.FirstOrDefault(s => s.Bounds.Contains(point))
            ?? screens.Primary
            ?? screens.All.FirstOrDefault();
        return screen?.Scaling ?? 1.0;
    }

    // White text with a black outline so it stays legible over any image,
    // including a black letterbox edge. Avalonia text has no native stroke,
    // so the outline is eight black copies offset around a white center. The
    // Text setter updates every layer.
    private sealed class OutlinedText : AvGrid
    {
        private readonly TextBlock[] _layers;

        public OutlinedText(string text, double fontSize, double thickness,
            TextTrimming? trimming = null, double maxWidth = double.PositiveInfinity)
        {
            var offsets = new (double dx, double dy)[]
            {
                (-thickness, -thickness), (0, -thickness), (thickness, -thickness),
                (-thickness, 0),                            (thickness, 0),
                (-thickness, thickness), (0, thickness), (thickness, thickness)
            };

            TextBlock MakeLayer(IBrush brush) => new()
            {
                Foreground = brush,
                FontSize = fontSize,
                FontWeight = FontWeight.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = trimming ?? TextTrimming.None,
                MaxWidth = maxWidth
            };

            _layers = new TextBlock[offsets.Length + 1];

            for (var i = 0; i < offsets.Length; i++)
            {
                _layers[i] = MakeLayer(Brushes.Black);
                _layers[i].RenderTransform = new TranslateTransform(offsets[i].dx, offsets[i].dy);
            }
            _layers[^1] = MakeLayer(Brushes.White);

            foreach (var layer in _layers) Children.Add(layer);
            Text = text;
        }

        public string Text
        {
            set { foreach (var layer in _layers) layer.Text = value; }
        }
    }
}
