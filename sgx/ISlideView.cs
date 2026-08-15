namespace sgx;

// The playback surface for a single grid. A SlideManager drives its grid's
// show by calling these methods; the implementation (a slide window) loads
// and displays the images. Prev/Next are pre-loaded so that advancing is an
// instant swap rather than a fresh disk read.

public interface ISlideView
{
    void SetVisible(string pathname);
    void SetPrev(string pathname);
    void SetNext(string pathname);
    void Advance(int direction, string pathname);
}
