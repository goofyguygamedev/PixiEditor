using Avalonia.Headless.XUnit;
using PixiEditor.Models.Handlers;
using PixiEditor.ViewModels;

namespace PixiEditor.Tests;

/// <summary>
/// Guards which tools Alt and the wheel step the palette for. The gesture is gated on a tool
/// painting with the primary colour, so a tool quietly losing that flag would lose the gesture
/// with nothing to say so.
/// </summary>
public class PaletteScrollReachTests : FullPixiEditorTest
{
    [AvaloniaFact]
    public void EveryToolThatPaintsWithTheColourCanStepThePalette()
    {
        string[] expected =
        [
            "Pen", "FloodFill", "RasterLine", "RasterShape",
            "GradientFill", "Shade", "Outline"
        ];

        List<string> wrong = new();

        foreach (string name in expected)
        {
            IToolHandler? tool = Tools().FirstOrDefault(t => t.ToolName == name);

            // A name that matches nothing fails rather than being skipped. A sweep that quietly
            // matches nothing proves nothing, and ToolName is derived from the class name, so a
            // rename would otherwise empty this test without a word.
            if (tool is null)
            {
                wrong.Add($"{name} (no such tool)");
            }
            else if (!tool.UsesColor)
            {
                wrong.Add($"{name} (does not paint a color)");
            }
        }

        Assert.Empty(wrong);
    }

    [AvaloniaFact]
    public void ToolsThatPaintNoColourAreLeftToZoom()
    {
        // Alt and the wheel still zoom for these, which is what it did before the gesture existed.
        foreach (string name in new[] { "MoveViewport", "Zoom" })
        {
            IToolHandler? tool = Tools().FirstOrDefault(t => t.ToolName == name);

            if (tool is not null)
            {
                Assert.False(tool.UsesColor, name);
            }
        }
    }

    private static IEnumerable<IToolHandler> Tools() =>
        ViewModelMain.Current.ToolsSubViewModel.AllToolSets.SelectMany(set => set.Tools).Distinct();
}
