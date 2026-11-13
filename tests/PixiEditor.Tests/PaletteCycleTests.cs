using System.Text.Json;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using PixiEditor.Helpers;

namespace PixiEditor.Tests;

/// <summary>
/// Covers stepping through a palette with the wheel, including the wrap the request turned on:
/// scrolling down from the first color reaches the last.
/// </summary>
public class PaletteCycleTests
{
    [Fact]
    public void ScrollingDownFromTheFirstColorReachesTheLast()
    {
        Assert.Equal(4, PaletteCycle.Step(count: 5, currentIndex: 0, scrollDelta: -1));
    }

    [Fact]
    public void ScrollingUpFromTheLastColorReachesTheFirst()
    {
        Assert.Equal(0, PaletteCycle.Step(count: 5, currentIndex: 4, scrollDelta: 1));
    }

    [Fact]
    public void ScrollingUpMovesForwardThroughThePalette()
    {
        Assert.Equal(3, PaletteCycle.Step(count: 5, currentIndex: 2, scrollDelta: 1));
    }

    [Fact]
    public void ScrollingDownMovesBackThroughThePalette()
    {
        Assert.Equal(1, PaletteCycle.Step(count: 5, currentIndex: 2, scrollDelta: -1));
    }

    [Fact]
    public void AColorThatIsNotInThePaletteEntersFromTheEndTheWheelCameFrom()
    {
        Assert.Equal(0, PaletteCycle.Step(count: 5, currentIndex: -1, scrollDelta: 1));
        Assert.Equal(4, PaletteCycle.Step(count: 5, currentIndex: -1, scrollDelta: -1));
    }

    [Fact]
    public void AnEmptyPaletteHasNowhereToGo()
    {
        Assert.Equal(-1, PaletteCycle.Step(count: 0, currentIndex: -1, scrollDelta: -1));
    }

    [Fact]
    public void AOneColorPaletteStaysWhereItIs()
    {
        Assert.Equal(0, PaletteCycle.Step(count: 1, currentIndex: 0, scrollDelta: -1));
        Assert.Equal(0, PaletteCycle.Step(count: 1, currentIndex: 0, scrollDelta: 1));
    }

    [Fact]
    public void AScrollOfNothingChangesNothing()
    {
        Assert.Equal(-1, PaletteCycle.Step(count: 5, currentIndex: 2, scrollDelta: 0));
    }

    [Fact]
    public void SteppingRepeatedlyWalksTheWholePaletteAndComesBack()
    {
        // Nine steps down through five colors: four to the start, a wrap, and four more.
        int index = 0;

        for (int i = 0; i < 10; i++)
        {
            index = PaletteCycle.Step(5, index, -1);
        }

        Assert.Equal(0, index);
    }
}

/// <summary>Covers the hint text that tells the artist the gesture exists.</summary>
public class PaletteCycleHintTests : FullPixiEditorTest
{
    [AvaloniaFact]
    public void ThePenSaysWhatAltAndTheWheelDo()
    {
        using Stream stream = AssetLoader.Open(new Uri("avares://PixiEditor/Data/Localization/Languages/en.json"));
        using JsonDocument document = JsonDocument.Parse(stream);
        HashSet<string> keys = document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();

        Assert.Contains("PEN_TOOL_ACTION_DISPLAY_PALETTE", keys);
        Assert.Contains("{0}", document.RootElement.GetProperty("PEN_TOOL_TOOLTIP").GetString()!);
    }
}
