namespace sgx;

// The in-memory playback model. The editor fills these in from the GUI just
// before a show starts: playback settings, the grid definitions, and the
// Content/Highlights image lists expanded from their raw path entries. The
// SlideManager for each grid runs against this shared state.

public static class Config
{
    // Single source of truth for supported image extensions; used by the
    // content picker's file list as well as playback expansion.
    public static readonly HashSet<string> GraphicsExtensions =
        new(StringComparer.InvariantCultureIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".bmp", ".webp", ".gif" };

    // Default font size for the slide file caption.
    public const double DefaultFileInfoSize = 20;

    // Playback settings ([Playback] section).
    public static PlaybackRandomizeMode RandomizeMode { get; set; } = PlaybackRandomizeMode.ShuffleSequences;
    public static PlaybackSequenceMode SequenceMode { get; set; } = PlaybackSequenceMode.ByFilename;
    public static HighlightPlayback HighlightMode { get; set; } = HighlightPlayback.SameAsContent;
    public static PlaybackStaggerMode StaggerMode { get; set; } = PlaybackStaggerMode.Staggered;
    public static double ShuffleTime { get; set; } = 10;
    public static int SequenceLength { get; set; } = 5;
    public static int HighlightFrequency { get; set; } = 5;

    // File caption placement, size, and content (optional, not shown in the GUI).
    public static FileInfoLocation FileInfoLocation { get; set; } = FileInfoLocation.Bottom;
    public static double FileInfoSize { get; set; } = DefaultFileInfoSize;
    public static FileInfoType FileInfoType { get; set; } = FileInfoType.Pathname;

    // Display areas ([Grids] section).
    public static List<Grid> Grids { get; } = new();

    // Expanded image lists used during playback ([Content] / [Highlights]).
    public static List<ImageData> Content { get; } = new();
    public static List<ImageData> Highlights { get; } = new();

    // Clears everything before a fresh Play run.
    public static void Reset()
    {
        Grids.Clear();
        Content.Clear();
        Highlights.Clear();
    }

    // Expands a raw list entry (a full pathname or a directory wildcard
    // ending in '*') into the target ImageData list.
    public static void AddImageData(List<ImageData> targetList, string pathname)
    {
        if (pathname.IsWildcardPath())
        {
            var dir = pathname.Substring(0, pathname.Length - 1);
            if (!Directory.Exists(dir)) return;
            foreach (var file in new DirectoryInfo(dir).EnumerateFiles())
            {
                AddFile(targetList, file);
            }
        }
        else if (File.Exists(pathname))
        {
            AddFile(targetList, new FileInfo(pathname));
        }
    }

    // Orders the Content and Highlights lists by the configured sequence key.
    public static void SortLists()
    {
        SortList(Content);
        SortList(Highlights);
    }

    private static void SortList(List<ImageData> list)
    {
        switch (SequenceMode)
        {
            case PlaybackSequenceMode.ByFilename:
                list.Sort((a, b) => string.Compare(
                    Path.GetFileName(a.Pathname), Path.GetFileName(b.Pathname),
                    StringComparison.InvariantCultureIgnoreCase));
                break;

            case PlaybackSequenceMode.ByDirectory:
                list.Sort((a, b) => string.Compare(a.Pathname, b.Pathname,
                    StringComparison.InvariantCultureIgnoreCase));
                break;

            case PlaybackSequenceMode.ByFullPath:
                list.Sort((a, b) => string.Compare(a.Pathname, b.Pathname,
                    StringComparison.Ordinal));
                break;

            case PlaybackSequenceMode.ByTimestamp:
                list.Sort((a, b) => DateTime.Compare(a.Timestamp, b.Timestamp));
                break;
        }
    }

    private static void AddFile(List<ImageData> targetList, FileInfo file)
    {
        if ((file.Attributes & FileAttributes.Hidden) != 0) return;
        if ((file.Attributes & FileAttributes.System) != 0) return;

        if (GraphicsExtensions.Contains(Path.GetExtension(file.Name)))
        {
            targetList.Add(new ImageData
            {
                Pathname = file.FullName,
                Timestamp = file.LastWriteTime
            });
        }
    }
}
