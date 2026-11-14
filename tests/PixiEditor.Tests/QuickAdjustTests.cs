using System.Text.Json;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using PixiEditor.ChangeableDocument.Helpers;

namespace PixiEditor.Tests;

/// <summary>
/// Covers the quick colour correction's neutral state and the strings for its per-value resets.
/// </summary>
public class QuickAdjustTests
{
    [Fact]
    public void TheNeutralCorrectionChangesNothing()
    {
        // What the popup starts from when nothing has been applied yet, and what each reset button
        // puts its own value back to.
        Assert.True(PixelAdjust.IsNeutral(ColorAdjustments.Neutral));
    }

    [Fact]
    public void AnyOneValueMakesACorrectionNoLongerNeutral()
    {
        Assert.False(PixelAdjust.IsNeutral(ColorAdjustments.Neutral with { Hue = 10 }));
        Assert.False(PixelAdjust.IsNeutral(ColorAdjustments.Neutral with { Saturation = 0.1 }));
        Assert.False(PixelAdjust.IsNeutral(ColorAdjustments.Neutral with { Lightness = 0.1 }));
        Assert.False(PixelAdjust.IsNeutral(ColorAdjustments.Neutral with { Contrast = 0.1 }));
    }
}

/// <summary>Covers the tooltips on the per-value reset buttons, which have no text of their own.</summary>
public class QuickAdjustStringTests : FullPixiEditorTest
{
    [AvaloniaFact]
    public void EveryResetButtonHasATooltip()
    {
        using Stream stream = AssetLoader.Open(new Uri("avares://PixiEditor/Data/Localization/Languages/en.json"));
        using JsonDocument document = JsonDocument.Parse(stream);
        HashSet<string> keys = document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();

        string[] missing = new[]
            {
                "QUICK_ADJUST_RESET_HUE", "QUICK_ADJUST_RESET_SATURATION",
                "QUICK_ADJUST_RESET_LIGHTNESS", "QUICK_ADJUST_RESET_CONTRAST"
            }
            .Where(key => !keys.Contains(key))
            .ToArray();

        Assert.Empty(missing);
    }
}
