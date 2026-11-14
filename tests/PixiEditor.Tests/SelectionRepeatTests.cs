using Drawie.Numerics;
using PixiEditor.Helpers;

namespace PixiEditor.Tests;

/// <summary>
/// Covers placing a repeat of the last selection's shape, which a double tap of Alt asks for.
/// </summary>
public class SelectionRepeatTests
{
    [Fact]
    public void AShapeIsCentredOnThePointer()
    {
        RectD bounds = new(0, 0, 16, 16);

        Assert.Equal(new VecI(92, 92), SelectionRepeat.OffsetToCentreOn(bounds, new VecI(100, 100)));
    }

    [Fact]
    public void AShapeAlreadyThereDoesNotMove()
    {
        RectD bounds = new(92, 92, 16, 16);

        Assert.Equal(VecI.Zero, SelectionRepeat.OffsetToCentreOn(bounds, new VecI(100, 100)));
    }

    [Fact]
    public void TheOffsetIsWholePixels()
    {
        // An odd size has its centre on a half pixel. The offset still has to be whole, or the
        // repeat would land half a pixel out and cover a different set of pixels.
        RectD bounds = new(0, 0, 15, 15);

        VecI offset = SelectionRepeat.OffsetToCentreOn(bounds, new VecI(50, 50));

        Assert.Equal(43, offset.X);
        Assert.Equal(43, offset.Y);
    }

    [Fact]
    public void AShapeAwayFromTheOriginKeepsItsSize()
    {
        RectD bounds = new(200, 40, 10, 20);

        VecI offset = SelectionRepeat.OffsetToCentreOn(bounds, new VecI(0, 0));

        Assert.Equal(new VecI(-205, -50), offset);
    }

    [Fact]
    public void TheTargetCanBeAboveAndLeftOfTheShape()
    {
        RectD bounds = new(100, 100, 8, 8);

        Assert.Equal(new VecI(-104, -104), SelectionRepeat.OffsetToCentreOn(bounds, new VecI(0, 0)));
    }
}
