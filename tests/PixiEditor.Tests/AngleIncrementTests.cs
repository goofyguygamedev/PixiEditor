using Drawie.Numerics;
using PixiEditor.Helpers;

namespace PixiEditor.Tests;

/// <summary>
/// Covers the line tool's adjustable Shift snapping, and that 45 degrees still behaves exactly as
/// the fixed version it replaced.
/// </summary>
public class AngleIncrementTests
{
    private static readonly VecD Start = new(10, 10);

    [Fact]
    public void FortyFiveDegreesMatchesTheFixedVersionItReplaced()
    {
        // The guard that matters: the default must not change what Shift has always done.
        VecD[] samples =
        [
            new(30, 12), new(12, 30), new(-5, 40), new(40, -5),
            new(11, 11), new(10, 40), new(40, 10), new(-20, -21)
        ];

        foreach (VecD sample in samples)
        {
            Assert.Equal(
                GeometryHelper.Get45IncrementedPosition(Start, sample),
                GeometryHelper.GetIncrementedPosition(Start, sample, 45));
        }
    }

    [Fact]
    public void NinetyDegreesLocksToHorizontalAndVertical()
    {
        // Mostly horizontal: the vertical offset is dropped.
        Assert.Equal(new VecD(50, 10), GeometryHelper.GetIncrementedPosition(Start, new VecD(50, 14), 90));

        // Mostly vertical: the horizontal offset is dropped.
        Assert.Equal(new VecD(10, 50), GeometryHelper.GetIncrementedPosition(Start, new VecD(14, 50), 90));
    }

    [Fact]
    public void ThirtyDegreesSnapsOntoAThirtyDegreeLine()
    {
        // A point near the 30-degree line should land on it, so the angle out of the start is 30.
        VecD snapped = GeometryHelper.GetIncrementedPosition(Start, new VecD(40, 28), 30);
        VecD line = snapped - Start;

        double degrees = Math.Abs(Math.Atan2(line.Y, line.X) * 180 / Math.PI);

        Assert.True(Math.Abs(degrees - 30) < 0.001, $"got {degrees}");
    }

    [Fact]
    public void AnOffAxisPointIsPulledOntoTheNearestLineNotSwungRound()
    {
        // Projection, not rotation: the snapped point is the closest point on the line, so it sits
        // nearer the start than the pointer does rather than keeping the pointer's distance.
        VecD pointer = new(50, 30);
        VecD snapped = GeometryHelper.GetIncrementedPosition(Start, pointer, 90);

        Assert.True((snapped - Start).Length < (pointer - Start).Length);
    }

    [Fact]
    public void AStepOfNothingLeavesThePointWhereItIs()
    {
        VecD pointer = new(33, 44);

        Assert.Equal(pointer, GeometryHelper.GetIncrementedPosition(Start, pointer, 0));
        Assert.Equal(pointer, GeometryHelper.GetIncrementedPosition(Start, pointer, -5));
    }

    [Fact]
    public void TheAlignedVersionLandsOnPixelCentres()
    {
        VecD snapped = GeometryHelper.GetIncrementedPositionAlignedWithPixelCenters(
            new VecD(10.2, 10.8), new VecD(30.4, 12.1), 45);

        Assert.Equal(0.5, Math.Abs(snapped.X % 1), 3);
        Assert.Equal(0.5, Math.Abs(snapped.Y % 1), 3);
    }
}
