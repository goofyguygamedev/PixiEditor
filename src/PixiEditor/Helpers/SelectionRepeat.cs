using Drawie.Numerics;

namespace PixiEditor.Helpers;

/// <summary>
/// Placing a repeat of the last selection's shape.
/// </summary>
public static class SelectionRepeat
{
    /// <summary>
    /// How far to move a shape of the given <paramref name="bounds"/> so it sits centred on
    /// <paramref name="target"/>.
    /// </summary>
    /// <remarks>
    /// The offset is whole pixels. A selection drawn on the pixel grid has to land back on it, or
    /// repeating a 16x16 selection would give edges half a pixel out and a different set of pixels
    /// each time.
    /// </remarks>
    public static VecI OffsetToCentreOn(RectD bounds, VecI target)
    {
        VecD centre = bounds.Center;

        return new VecI(
            (int)Math.Round(target.X - centre.X, MidpointRounding.AwayFromZero),
            (int)Math.Round(target.Y - centre.Y, MidpointRounding.AwayFromZero));
    }
}
