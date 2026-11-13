namespace PixiEditor.Helpers;

/// <summary>
/// Steps through a palette, for scrolling from one color to the next.
/// </summary>
public static class PaletteCycle
{
    /// <summary>
    /// The palette entry a scroll of <paramref name="scrollDelta"/> should land on, or -1 when
    /// there is nowhere to go.
    /// </summary>
    /// <remarks>
    /// The ends join up, so scrolling down from the first color reaches the last rather than
    /// stopping: a palette is a ring to step around, not a list to fall off.
    /// </remarks>
    /// <param name="count">How many colors the palette holds.</param>
    /// <param name="currentIndex">
    /// Where the current color sits in the palette, or any out-of-range value when the current
    /// color is not one of them.
    /// </param>
    /// <param name="scrollDelta">Wheel movement; positive is up, negative is down.</param>
    public static int Step(int count, int currentIndex, double scrollDelta)
    {
        if (count <= 0 || scrollDelta == 0)
        {
            return -1;
        }

        bool forward = scrollDelta > 0;

        if (currentIndex < 0 || currentIndex >= count)
        {
            // The current color is not in the palette, so there is no position to step from.
            // Entering at the end the wrap would have come from keeps the first scroll going the
            // way the wheel was turned.
            return forward ? 0 : count - 1;
        }

        int step = forward ? 1 : -1;
        return ((currentIndex + step) % count + count) % count;
    }
}
