namespace sgx;

// Configuration option sets. Each enum's members are declared in the same
// order as the matching GUI dropdown so that a dropdown's SelectedIndex is
// the enum value, and each member name is the token written to the .sgx file.

public enum GridAdvanceMode
{
    Automatic = 0,
    Manual = 1
}

public enum GridResizeMode
{
    LargestDimension = 0,
    ByWidth = 1,
    ByHeight = 2,
    StretchToFit = 3,
    NoResize = 4
}

public enum PlaybackRandomizeMode
{
    ShuffleSequences = 0,
    Sequential = 1
}

public enum PlaybackSequenceMode
{
    ByFilename = 0,
    ByDirectory = 1,
    ByFullPath = 2,
    ByTimestamp = 3
}

public enum PlaybackStaggerMode
{
    Staggered = 0,
    Synchronized = 1
}

public enum HighlightPlayback
{
    SameAsContent = 0,
    AlwaysShuffle = 1,
    AlwaysSequential = 2
}

// Where the slide file caption appears. Not shown in the GUI; set only in the
// .sgx file. Center matches the grid identification numbers; Top and Bottom
// are left-aligned.
public enum FileInfoLocation
{
    Top = 0,
    Center = 1,
    Bottom = 2
}

// What the slide file caption shows. Not shown in the GUI; set only in the
// .sgx file. Pathname is the full path; Filename is just the file name.
public enum FileInfoType
{
    Pathname = 0,
    Filename = 1
}
