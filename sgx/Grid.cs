namespace sgx;

// A single display area. The definition fields (X, Y, W, H, AdvanceMode,
// ResizeMode) are edited in the GUI and saved to the [Grids] section.
// Slide and View are populated only during playback.

public class Grid
{
    // Assigned sequentially, corresponds to the List<Grid> index.
    public int Id { get; set; }

    // From the .sgx file / grid editor.
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public GridAdvanceMode AdvanceMode { get; set; } = GridAdvanceMode.Automatic;
    public GridResizeMode ResizeMode { get; set; } = GridResizeMode.LargestDimension;

    // Playback-only. The View is the Avalonia window that renders this grid;
    // Slide drives which image the View shows. Both are assigned by the
    // playback controller before the slideshow runs (null while editing).
    public SlideManager Slide { get; set; } = null!;
    public ISlideView View { get; set; } = null!;

    // Shown in the grid ListBox.
    public string ListBoxDisplay => $"({X},{Y}),({W}x{H})";

    public override string ToString() => ListBoxDisplay;
}
