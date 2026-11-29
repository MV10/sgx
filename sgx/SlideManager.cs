namespace sgx;

// Drives one grid's slideshow: it pre-computes the entire playback sequence
// (Content interleaved with Highlights), tracks the current position, and
// pushes the visible/prev/next images to the grid's ISlideView.

public class SlideManager
{
    public Grid ForGrid { get; private set; }

    // Monotonic: the tick time when the next auto-advance fires
    // (Stopwatch-based, immune to wall-clock changes).
    public TimeSpan AutoAdvanceTime { get; private set; } = TimeSpan.MaxValue;

    private readonly Random random = new();
    private readonly List<int> PlaybackSequence = new();
    private bool AutoAdvance;
    private bool HighlightsOnly;

    private int PlaybackIndex;

    public SlideManager(Grid grid)
    {
        ForGrid = grid;
        PlaybackController.StartClock();
        AutoAdvance = (ForGrid.AdvanceMode == GridAdvanceMode.Automatic);
        GetPlaybackSequence();
        PlaybackIndex = 0;
        // caller should invoke ReloadAll(true) after the constructor
    }

    public void Next()
    {
        SetNextAdvanceTime();
        ShowSlide(+1);
    }

    public void Previous()
    {
        SetNextAdvanceTime();
        ShowSlide(-1);
    }

    public void ToggleManualAdvance()
    {
        AutoAdvance = !AutoAdvance;
        SetNextAdvanceTime();
    }

    public void ToggleHighlightsOnly()
    {
        // Highlights-only mode is meaningless without highlights; ignore it.
        if (Config.Highlights.Count == 0) return;

        HighlightsOnly = !HighlightsOnly;
        ShowSlide(0, changeHighlightsMode: true);
    }

    public void ReloadAll(bool setNextAdvanceTime = false)
    {
        var pathname = ResolvePathname(PlaybackIndex);
        ForGrid.View.SetVisible(pathname);

        var index = PlaybackIndex;
        AdvanceIndex(ref index, -1);
        pathname = ResolvePathname(index);
        ForGrid.View.SetPrev(pathname);

        index = PlaybackIndex;
        AdvanceIndex(ref index, +1);
        pathname = ResolvePathname(index);
        ForGrid.View.SetNext(pathname);

        if (setNextAdvanceTime) SetNextAdvanceTime();
    }

    private void GetPlaybackSequence()
    {
        // Each slide stores its own separate playback sequence which the show references.
        // The entire playlist series is pre-determined. The PlaybackSequence list of
        // integers identifies the Content index (positive) or Highlights index (negative)
        // to be played. This way, it is possible to manually step forwards and backwards
        // through the entire sequence at any time, and also to toggle between content-only
        // and highlight-only display modes. Because there is no "negative zero" which would
        // make it impossible to reference Highlights[0] in this scheme, int.MinValue is used
        // to represent that special case.

        // All Content items are guaranteed to be included. For short Content lists, some or
        // even none of the Highlights may appear as those sequences are added randomly
        // according to the HighlightFreq percentage-chance setting.

        // Sequential mode plays Content straight through in list order; otherwise
        // Content is emitted as shuffled blocks of up to SequenceLength images.
        var sequential = Config.RandomizeMode == PlaybackRandomizeMode.Sequential;
        var seqlen = Config.SequenceLength;

        // Highlights are shuffled when explicitly asked, or when they follow the
        // Content setting and Content itself is being shuffled.
        var shuffleHighlights =
            Config.HighlightMode == HighlightPlayback.AlwaysShuffle
            || (Config.HighlightMode == HighlightPlayback.SameAsContent
                && Config.RandomizeMode == PlaybackRandomizeMode.ShuffleSequences);

        var contentIDs = Enumerable.Range(0, Config.Content.Count).ToList();
        var highlightIDs = Config.Highlights.Count > 0 ? Enumerable.Range(0, Config.Highlights.Count).ToList() : new List<int>(1);
        PlaybackSequence.Clear();

        while (contentIDs.Count > 0)
        {
            List<int> target;
            int multiplier;

            // decide if we're adding Highlight index values or Content index values
            if (contentIDs.Count == 0 || (highlightIDs.Count > 0 && random.Next(1, 101) <= Config.HighlightFrequency))
            {
                multiplier = -1;
                target = highlightIDs;
            }
            else
            {
                multiplier = 1;
                target = contentIDs;
            }

            // choose where this block starts and how many items it adds
            int index;
            int countdown;
            if (sequential && multiplier == 1)
            {
                index = 0;                  // Content plays from the front, in order
                countdown = target.Count;   // consume all remaining Content this pass
            }
            else
            {
                index = random.Next(target.Count);
                countdown = random.Next(1, seqlen + 1) + 2;
            }

            while (countdown > 0 && index < target.Count)
            {
                // highlights might always be randomized (no sequencing)
                if (multiplier == -1 && shuffleHighlights)
                {
                    index = random.Next(target.Count);
                }

                var storedIndex = target[index] * multiplier;

                // special case for Highlights[0] since "negative zero" isn't possible
                if (storedIndex == 0 && multiplier == -1) storedIndex = int.MinValue;

                PlaybackSequence.Add(storedIndex);

                // by removing the selected entry, the next item "moves into" the [index] slot
                // making it the next one added in the sequence in the next pass (unless randomized)
                target.RemoveAt(index);

                countdown--;
            }

            // highlights should never "run out"
            if (Config.Highlights.Count > 0 && highlightIDs.Count == 0)
            {
                highlightIDs = Enumerable.Range(0, Config.Highlights.Count).ToList();
            }
        }
    }

    private string ResolvePathname(int index)
    {
        if (PlaybackSequence[index] > -1)
        {
            return Config.Content[PlaybackSequence[index]].Pathname;
        }

        // special case for Highlights[0] since "negative zero" isn't possible
        var i = PlaybackSequence[index] > int.MinValue ? PlaybackSequence[index] * -1 : 0;
        return Config.Highlights[i].Pathname;
    }

    private void AdvanceIndex(ref int index, int advance)
    {
        // when highlights-only mode is active, the current index is randomly selected,
        // then it skips forward until it finds a highlight entry; note this means you can't
        // manually move forward and backward in this mode
        if (HighlightsOnly)
        {
            var nodupe = index;
            index = random.Next(PlaybackSequence.Count);
            do
            {
                index += 1;
                WrapIndex(ref index);
            } while (PlaybackSequence[index] > -1 && index != nodupe);
        }
        // otherwise we're just incrementing forward or backwards (or not at all)
        else
        {
            index += advance;
            WrapIndex(ref index);
        }
    }

    private void WrapIndex(ref int index)
    {
        if (index < 0) index = PlaybackSequence.Count - 1;
        if (index == PlaybackSequence.Count) index = 0;
    }

    private void SetNextAdvanceTime()
    {
        if (!AutoAdvance)
        {
            AutoAdvanceTime = TimeSpan.MaxValue;
            return;
        }

        double stagger = (Config.StaggerMode == PlaybackStaggerMode.Staggered) ? random.Next(1000) - 500 : 0;
        AutoAdvanceTime = PlaybackController.Now + TimeSpan.FromSeconds(Config.ShuffleTime + stagger);
    }

    private void ShowSlide(int direction = 0, bool changeHighlightsMode = false)
    {
        // advance should be 0 when changing highlights mode, but index can
        // still change if the current index is not already a highlight image

        AdvanceIndex(ref PlaybackIndex, direction);

        if (!changeHighlightsMode)
        {
            if (direction == +1 || direction == -1)
            {
                var index = PlaybackIndex;
                AdvanceIndex(ref index, direction);
                ForGrid.View.Advance(direction, ResolvePathname(index));
            }
            // View.Advance will request a render
        }
        else
        {
            // reload all three and render when changing highlights mode
            ReloadAll();
        }
    }
}
