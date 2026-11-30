using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Numerics;
using PixiEditor.Models.Handlers;
using PixiEditor.Models.Handlers.Tools;
using PixiEditor.Models.Tools;
using PixiEditor.ViewModels;
using PixiEditor.ViewModels.Document;
using PixiEditor.ViewModels.SubViewModels;
using PixiEditor.ViewModels.Tools.Tools;

namespace PixiEditor.Tests;

/// <summary>
/// What keeps the brush and eraser ghost outline on screen: the overlay only hears about pointer
/// movement while its document's overlay events are not suppressed, and the tool switch that
/// installs the overlay has to run to the end.
/// </summary>
public class BrushOverlayTests : FullPixiEditorTest
{
    private sealed class FakeDocument : IOverlaySuppressible
    {
        public readonly List<string> Suppressors = new();
        public void SuppressAllOverlayEvents(string suppressor) => Suppressors.Add(suppressor);
        public void RestoreAllOverlayEvents(string suppressor) => Suppressors.Remove(suppressor);
    }

    /// <summary>
    /// The fault this guards. Alt switches to the colour picker transiently; switching tab or
    /// closing the document before it is deselected used to lift the suppression from whatever
    /// document was active by then, leaving the first one suppressed for the rest of the session
    /// - and a suppressed document hands its overlays no pointer events, so the brush shape
    /// overlay is never told where the pointer is and the ghost outline never appears again.
    /// </summary>
    [AvaloniaFact]
    public void SuppressionIsLiftedFromTheDocumentItWasPutOn()
    {
        FakeDocument first = new(), second = new();
        OverlaySuppression suppression = new();

        suppression.SuppressOn(first, "Color Picker");
        Assert.Equal(["Color Picker"], first.Suppressors);

        // The artist switches tab while the tool is still selected, then lets Alt go.
        suppression.Restore();

        Assert.Empty(first.Suppressors);
        Assert.Empty(second.Suppressors);
    }

    [AvaloniaFact]
    public void SuppressionMovesWithTheDocumentRatherThanStacking()
    {
        FakeDocument first = new(), second = new();
        OverlaySuppression suppression = new();

        suppression.SuppressOn(first, "Move Viewport");
        suppression.SuppressOn(second, "Move Viewport");

        Assert.Empty(first.Suppressors);
        Assert.Equal(["Move Viewport"], second.Suppressors);
    }

    [AvaloniaFact]
    public void LiftingTwiceOrWithNothingHeldIsHarmless()
    {
        FakeDocument document = new();
        OverlaySuppression suppression = new();

        suppression.Restore();
        suppression.SuppressOn(document, "Color Picker");
        suppression.Restore();
        suppression.Restore();

        Assert.Empty(document.Suppressors);
    }

    [AvaloniaFact]
    public void SuppressingWithNoDocumentLiftsWhatIsHeld()
    {
        FakeDocument document = new();
        OverlaySuppression suppression = new();

        suppression.SuppressOn(document, "Color Picker");
        suppression.SuppressOn(null, "Color Picker");

        Assert.Empty(document.Suppressors);
        Assert.Null(suppression.Held);
    }

    /// <summary>
    /// The fault this guards. OnToolSelected guarded ViewModelMain but not the active document,
    /// so picking a brush tool with no document open threw, and the throw abandoned the rest of
    /// the tool switch - the tool was left not active and without its cursor.
    /// </summary>
    [AvaloniaFact]
    public void ABrushToolCanBeSelectedWithNoDocumentOpen()
    {
        ToolsViewModel tools = (ToolsViewModel)ViewModelMain.Current!.ToolsSubViewModel;
        Assert.Null(ViewModelMain.Current.DocumentManagerSubViewModel.ActiveDocument);

        foreach (IToolHandler tool in tools.AllToolSets.SelectMany(set => set.Tools)
                     .OfType<BrushBasedToolViewModel>().Distinct())
        {
            tools.SetActiveTool(tool, false);
            Dispatcher.UIThread.RunJobs();

            Assert.Same(tool, tools.ActiveTool);
            // Set after OnToolSelected, so it is false whenever that threw.
            Assert.True(tool.IsActive, $"{tool.ToolName} was not made active");
        }
    }
}
