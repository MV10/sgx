namespace sgx;

// One playable image resolved from a Content or Highlights list entry.

public class ImageData
{
    public string Pathname { get; set; } = string.Empty;

    // Last-write time of the file, used by ByTimestamp sequencing.
    public DateTime Timestamp { get; set; }
}
