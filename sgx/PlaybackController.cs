using System;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace sgx;

// Runs a slideshow across all grids. It creates one SlideWindow per grid,
// gives each grid a SlideManager, drives auto-advance from a single timer,
// and routes input to either the active grid or every grid at once.

public class PlaybackController
{
    private static readonly TimeSpan IdentifyDuration = TimeSpan.FromSeconds(1.5);

    // Monotonic show clock shared by the slide managers. Wall-clock time
    // (DateTime.Now) misbehaves when the system clock is stepped by NTP or
    // resumes from suspend; elapsed high-resolution time does not.
    private static readonly Stopwatch ClockValue = new();

    public static TimeSpan Now => ClockValue.Elapsed;

    public static void StartClock()
    {
        if (!ClockValue.IsRunning) ClockValue.Start();
    }

    private readonly Window _editor;
    private readonly List<SlideWindow> _windows = new();

    private DispatcherTimer? _timer;
    private int _activeGrid;
    private bool _allGrids;

    public PlaybackController(Window editor)
    {
        _editor = editor;
    }

    public void Start()
    {
        _activeGrid = 0;
        _allGrids = false;

        // Build a window and slide manager for each grid, then load the first
        // image (plus its neighbors) before anything is shown.
        foreach (var grid in Config.Grids)
        {
            var window = new SlideWindow(grid, this, _editor.Screens);
            grid.View = window;
            grid.Slide = new SlideManager(grid);
            _windows.Add(window);
        }

        foreach (var grid in Config.Grids)
        {
            grid.Slide.ReloadAll(setNextAdvanceTime: true);
        }

        _editor.Hide();
        foreach (var window in _windows) window.Show();
        _windows.FirstOrDefault()?.Activate();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private void Stop()
    {
        _timer?.Stop();
        _timer = null;

        foreach (var window in _windows) window.Close();
        _windows.Clear();

        foreach (var grid in Config.Grids)
        {
            grid.Slide = null!;
            grid.View = null!;
        }

        _editor.Show();
        _editor.Activate();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var now = Now;
        foreach (var grid in Config.Grids)
        {
            if (now >= grid.Slide.AutoAdvanceTime) grid.Slide.Next();
        }
    }

    // Keyboard input arrives from whichever slide window has focus; the command
    // itself is applied to the active grid (or all grids when toggled on). The
    // key symbol is the produced character, used for the file-info toggle so it
    // works regardless of keyboard layout or Oem key-code differences.
    public void OnKey(Key key, string? symbol)
    {
        // File-info toggle: backslash, pipe, or forward slash.
        if (symbol is "\\" or "|" or "/"
            || key is Key.OemPipe or Key.OemBackslash or Key.OemQuestion)
        {
            foreach (var window in _windows) window.ToggleCaption();
            return;
        }

        // All-grids toggle: the backtick key, shifted or not. Matching the
        // produced character makes it work regardless of keyboard layout or
        // Oem key-code differences.
        if (symbol is "`" or "~" || key is Key.OemTilde)
        {
            // All-grids is a pure display mode; the active grid keeps tracking
            // pointer contact throughout, so no special handling is needed
            // when the mode ends.
            _allGrids = !_allGrids;
            if (_allGrids)
            {
                foreach (var window in _windows) window.FlashIdentify(IdentifyDuration);
            }
            else
            {
                _windows[_activeGrid].FlashIdentify(IdentifyDuration);
            }
            return;
        }

        switch (key)
        {
            case Key.Escape:
                Stop();
                return;

            case Key.I:
                foreach (var window in _windows) window.FlashIdentify(IdentifyDuration);
                return;

            case Key.Space:
                Apply(g => g.Slide.ToggleManualAdvance());
                return;

            case Key.Enter:
                Apply(g => g.Slide.ToggleHighlightsOnly());
                return;

            case Key.Left:
                Apply(g => g.Slide.Previous());
                return;

            case Key.Right:
                Apply(g => g.Slide.Next());
                return;
        }

        var digit = DigitFromKey(key);
        if (digit >= 0 && digit < Config.Grids.Count)
        {
            _activeGrid = digit;
            _allGrids = false;
            _windows[digit].FlashIdentify(IdentifyDuration);
        }
    }

    // A mouse button on a specific window advances that window's grid and makes
    // it the active grid. In all-grids mode the advance applies to every grid and
    // the mode stays on, matching the keyboard path.
    public void OnPointerButton(int gridId, bool previous)
    {
        _activeGrid = gridId;
        Apply(g =>
        {
            if (previous) g.Slide.Previous();
            else g.Slide.Next();
        });
    }

    // Pointer contact without an advance (middle-click): select the grid.
    public void OnPointerSelect(int gridId)
    {
        Console.WriteLine($"sgx: select grid={gridId} (was {_activeGrid}, all={_allGrids})");
        _activeGrid = gridId;
        _windows[gridId].FlashIdentify(IdentifyDuration);
    }

    // Wheel scroll advances the grid beneath the pointer without changing
    // the selection, like scrolling a desktop window without focusing it.
    // In all-grids mode every grid advances, matching the other inputs.
    public void OnWheel(int gridId, double delta)
    {
        if (_allGrids)
        {
            foreach (var grid in Config.Grids)
                Step(grid, delta);
        }
        else if (gridId >= 0 && gridId < Config.Grids.Count)
        {
            Step(Config.Grids[gridId], delta);
        }
    }

    private void Step(Grid grid, double delta)
    {
        if (delta < 0) grid.Slide.Next();
        else if (delta > 0) grid.Slide.Previous();
    }

    private void Apply(Action<Grid> action)
    {
        if (_allGrids)
        {
            foreach (var grid in Config.Grids) action(grid);
        }
        else if (_activeGrid >= 0 && _activeGrid < Config.Grids.Count)
        {
            action(Config.Grids[_activeGrid]);
        }
    }

    private static int DigitFromKey(Key key)
    {
        if (key >= Key.D0 && key <= Key.D9) return key - Key.D0;
        if (key >= Key.NumPad0 && key <= Key.NumPad9) return key - Key.NumPad0;
        return -1;
    }
}
