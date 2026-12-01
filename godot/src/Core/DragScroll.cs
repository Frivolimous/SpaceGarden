namespace SpaceGarden.Core;

// Drag to scroll (the Almanac; Jeremy, Dec 1): a press anywhere on a scrolling page, then a move, scrolls it as if the
// page were held. A press that stays within Threshold of where it began is still a click (a card's bin); once the
// pointer has gone further it's a drag for good, until it's let go, and the click it began is dropped. Pointer and
// scroll are in the same units (pixels), the scroll growing downwards: dragging up shows what is further down.
public sealed class DragScroll
{
    // How far (in pixels) the pointer may wander before a press becomes a drag.
    public readonly float Threshold;

    float startPointer, startScroll;

    public DragScroll(float threshold) => Threshold = threshold;

    // Held: from a press until it's let go.
    public bool Held { get; private set; }

    // Past the threshold since the press: the page follows the pointer, and the press is no longer a click.
    public bool Dragging { get; private set; }

    // A press began at this pointer height, the page scrolled this far.
    public void Press(float pointer, float scroll)
    {
        Held = true;
        Dragging = false;
        startPointer = pointer;
        startScroll = scroll;
    }

    // The pointer is at this height, still held: the page's scroll if it's a drag (the page held where it was
    // grabbed), else null (still a click, the page left alone).
    public float? Move(float pointer)
    {
        if (!Held) return null;
        float moved = pointer - startPointer;
        if (!Dragging && Math.Abs(moved) <= Threshold) return null;
        Dragging = true;
        return startScroll - moved;
    }

    // The page stopped short of where the drag asked (its top or foot): held from here instead, so turning back moves
    // it at once.
    public void Stopped(float pointer, float scroll)
    {
        startPointer = pointer;
        startScroll = scroll;
    }

    // Let go: whether it was a click (never past the threshold) rather than a drag.
    public bool Release()
    {
        bool click = Held && !Dragging;
        Held = false;
        Dragging = false;
        return click;
    }
}
