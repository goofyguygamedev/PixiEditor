using Microsoft.Extensions.DependencyInjection;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using PixiEditor.Models.Tools;
using Avalonia.Threading;
using ChunkyImageLib.DataHolders;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Backend.Core.Numerics;
using Drawie.Backend.Core.Surfaces;
using Drawie.Backend.Core.Vector;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument;
using PixiEditor.ChangeableDocument.Actions;
using PixiEditor.ChangeableDocument.Actions.Generated;
using PixiEditor.ChangeableDocument.Actions.Undo;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.ChangeableDocument.Enums;
using PixiEditor.ChangeableDocument.Rendering.ContextData;
using PixiEditor.Models.Controllers.InputDevice;
using PixiEditor.Models.Handlers;
using PixiEditor.Models.Handlers.Tools;
using PixiEditor.ViewModels;
using PixiEditor.ViewModels.Tools.Tools;
using PixiEditor.ViewModels.Tools.ToolSettings.Settings;
using PixiEditor.Models.Position;
using PixiEditor.ViewModels.Document;

namespace PixiEditor.Tests;

/// <summary>
/// Covers the magic wand re-selecting while its tolerance is being changed. The update used to
/// carry only the clicked point, so a new tolerance reached the change but never the selection -
/// the result looked frozen at whatever the first click produced.
/// </summary>
public class MagicWandLiveToleranceTests : FullPixiEditorTest
{
    private const int CanvasSize = 16;

    /// <summary>A canvas of one colour with a block of a very slightly different one at 4,4.</summary>
    private static readonly Color Surrounding = new(255, 128, 0);
    private static readonly Color NearlyTheSame = new(255, 138, 0);

    [AvaloniaFact]
    public void RaisingTheToleranceWidensTheSelectionWithoutAnotherClick()
    {
        (DocumentChangeTracker tracker, Guid layer) = CanvasWithANearlyIdenticalBlock();
        VecI insideTheBlock = new(5, 5);

        Select(tracker, layer, insideTheBlock, tolerance: 0f);
        Assert.Equal(new VecI(4, 4), (VecI)SelectionSize(tracker));

        // The same click, a wider tolerance. This is the update that used to be dropped: the
        // surrounding colour is close enough now, so the selection should take in the whole canvas.
        Select(tracker, layer, insideTheBlock, tolerance: 1f);
        Assert.Equal(new VecI(CanvasSize, CanvasSize), (VecI)SelectionSize(tracker));

        // And back down again, which is what dragging the slider does.
        Select(tracker, layer, insideTheBlock, tolerance: 0f);
        Assert.Equal(new VecI(4, 4), (VecI)SelectionSize(tracker));

        Run(tracker, new EndMagicWand_Action(), new ChangeBoundary_Action());
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheLayerEyeShowsHiddenPixelsWhileTheWandSelectionIsLive(bool showSampledLayer)
    {
        var (tracker, sampledLayer) = CanvasWithANearlyIdenticalBlock();
        Guid layerToShow = sampledLayer;
        VecI testPixel = new(5, 5);
        Color expected = NearlyTheSame;
        if (!showSampledLayer)
        {
            layerToShow = Guid.NewGuid();
            Run(tracker,
                new CreateStructureMember_Action(tracker.Document.NodeGraph.OutputNode!.Id, layerToShow, typeof(ImageLayerNode), Guid.Empty),
                new FloodFill_Action(layerToShow, testPixel, Colors.Blue, false, 0f, FloodFillMode.Overlay, false, true, 0),
                new ChangeBoundary_Action());
            expected = Colors.Blue;
        }

        Run(tracker, new StructureMemberIsVisible_Action(false, layerToShow), new ChangeBoundary_Action());
        using DocumentViewModel document = new(tracker.Document, Guid.NewGuid());
        document.SetSelectedMember(document.StructureHelper.FindNode<IStructureMemberHandler>(sampledLayer));
        var member = document.StructureHelper.FindNode<IStructureMemberHandler>(layerToShow)!;
        VecI size = new(CanvasSize);
        Guid viewportId = Guid.NewGuid();
        document.Operations.AddOrUpdateViewport(new ViewportInfo(0, size / 2, size, new ViewportData(),
            default, default, default, new RectD(VecD.Zero, size), "DEFAULT", SamplingOptions.Default,
            size, ChunkResolution.Full, viewportId, Delayed: false, IsScene: true,
            HighResRendering: false, InvalidateVisual: () => { }));
        Dispatcher.UIThread.RunJobs();

        Assert.False(member.IsVisibleBindable);
        Assert.NotEqual(expected, document.SceneTextures[viewportId].GetSrgbPixel(testPixel));

        VecD click = new(5.5, 5.5);
        MouseOnCanvasEventArgs pointer = new(MouseButton.Left, PointerType.Mouse,
            new PointerInfo { PositionOnCanvas = click, Pressure = 1, IsLeftButtonPressed = true },
            KeyModifiers.None, 1, new PointerPointProperties(), 1, document);
        document.EventInlet.OnCanvasMouseMove(pointer);
        document.EventInlet.OnCanvasLeftMouseButtonDown(pointer);
        document.Tools.UseMagicWandTool();
        document.EventInlet.OnCanvasLeftMouseButtonUp(click);
        Dispatcher.UIThread.RunJobs();

        Assert.True(document.UpdateableChangeActive);
        Assert.False(document.BlockingUpdateableChangeActive);
        Assert.Equal(new VecD(4, 4), document.SelectionPathBindable.TightBounds.Size);

        // This setter is the same entry point the layer eye uses.
        member.IsVisibleBindable = true;
        Dispatcher.UIThread.RunJobs();

        Assert.True(member.IsVisibleBindable);
        Assert.True(document.AccessInternalReadOnlyDocument().FindMemberOrThrow(layerToShow).IsVisible.Value);
        Assert.Equal(expected, document.SceneTextures[viewportId].GetSrgbPixel(testPixel));
        Assert.False(document.UpdateableChangeActive);
        Assert.Equal(new VecD(4, 4), document.SelectionPathBindable.TightBounds.Size);

        document.Operations.Undo();
        Dispatcher.UIThread.RunJobs();

        Assert.True(document.SelectionPathBindable.IsEmpty);
        Assert.True(member.IsVisibleBindable);
        Assert.Equal(expected, document.SceneTextures[viewportId].GetSrgbPixel(testPixel));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShadeUsesTheWandContourAcrossAToolSwitch(bool processWandPreviewFirst)
    {
        var (tracker, layer) = CanvasWithANearlyIdenticalBlock();
        using DocumentViewModel document = new(tracker.Document, Guid.NewGuid());
        document.SetSelectedMember(document.StructureHelper.FindNode<IStructureMemberHandler>(layer));

        var services = ViewModelMain.Current!.Services;
        var shade = services.GetRequiredService<IShadeToolHandler>();
        services.GetRequiredService<IColorsHandler>().PrimaryColor = Colors.Black;
        shade.SetAngle(0);
        shade.Toolbar.GetSetting(nameof(ShadeToolViewModel.Spread))!.Value = 0f;
        shade.Toolbar.GetSetting(nameof(ShadeToolViewModel.Thickness))!.Value = 2d;
        shade.Toolbar.GetSetting(nameof(ShadeToolViewModel.Strength))!.Value = 1f;

        VecD point = new(5.5, 5.5);
        MouseOnCanvasEventArgs pointer = new(MouseButton.Left, PointerType.Mouse,
            new PointerInfo { PositionOnCanvas = point, Pressure = 1, IsLeftButtonPressed = true },
            KeyModifiers.None, 1, new PointerPointProperties(), 1, document);

        document.EventInlet.OnCanvasMouseMove(pointer);
        document.EventInlet.OnCanvasLeftMouseButtonDown(pointer);
        document.Tools.UseMagicWandTool();
        document.EventInlet.OnCanvasLeftMouseButtonUp(point);
        if (processWandPreviewFirst)
        {
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new VecD(4, 4), document.SelectionPathBindable.TightBounds.Size);
        }
        document.Operations.TryStopToolLinkedExecutor();

        document.EventInlet.OnCanvasLeftMouseButtonDown(pointer);
        document.Tools.UseShadeTool();
        document.EventInlet.OnCanvasLeftMouseButtonUp(point);
        Dispatcher.UIThread.RunJobs();

        var image = ((ImageLayerNode)tracker.Document.FindMemberOrThrow(layer)).GetLayerImageAtFrame(0)!;
        Assert.Equal(Colors.Black, image.GetMostUpToDatePixel(new VecI(7, 5)));
        Assert.Equal(Surrounding, image.GetMostUpToDatePixel(new VecI(8, 5)));

        document.Operations.TryStopToolLinkedExecutor();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Colors.Black, image.GetCommittedPixel(new VecI(7, 5)));
        Assert.Equal(Surrounding, image.GetCommittedPixel(new VecI(8, 5)));
        Assert.Equal(new VecD(4, 4), document.SelectionPathBindable.TightBounds.Size);
    }

    [AvaloniaFact]
    public void WandStartsFromThePressEvenWithoutAnEarlierPointerMove()
    {
        var (tracker, layer) = CanvasWithANearlyIdenticalBlock();
        using DocumentViewModel document = new(tracker.Document, Guid.NewGuid());
        document.SetSelectedMember(document.StructureHelper.FindNode<IStructureMemberHandler>(layer));

        ClickWand(document, new VecD(5.5, 5.5));

        Assert.Equal(new VecD(4, 4), document.SelectionPathBindable.TightBounds.Size);
    }

    [AvaloniaTheory]
    [InlineData(DocumentScope.SingleLayer)]
    [InlineData(DocumentScope.Canvas)]
    public void WandOnlyReferencesOtherLayersInCanvasScope(DocumentScope scope)
    {
        var (tracker, layer) = CanvasWithANearlyIdenticalBlock();
        Guid other = Guid.NewGuid();
        Run(tracker,
            new CreateStructureMember_Action(tracker.Document.NodeGraph.OutputNode!.Id, other, typeof(ImageLayerNode), Guid.Empty),
            new FloodFill_Action(other, new VecI(0, 0), Colors.Blue, false, 0f, FloodFillMode.Overlay, false, true, 0),
            new ChangeBoundary_Action());

        using DocumentViewModel document = new(tracker.Document, Guid.NewGuid());
        document.SetSelectedMember(document.StructureHelper.FindNode<IStructureMemberHandler>(layer));
        document.AddSoftSelectedMember(document.StructureHelper.FindNode<IStructureMemberHandler>(other)!);
        var wand = ViewModelMain.Current!.Services.GetRequiredService<IMagicWandToolHandler>();
        var scopeSetting = (EnumSettingViewModel<DocumentScope>)wand.Toolbar.GetSetting(nameof(MagicWandToolViewModel.DocumentScope))!;
        DocumentScope previousScope = scopeSetting.Value;
        try
        {
            scopeSetting.Value = scope;
            Assert.Equal(scope, wand.DocumentScope);
            VecD point = new(5.5, 5.5);
            document.EventInlet.OnCanvasMouseMove(PointerAt(document, point));
            ClickWand(document, point);

            double expected = scope == DocumentScope.SingleLayer ? 4 : CanvasSize;
            Assert.Equal(new VecD(expected, expected), document.SelectionPathBindable.TightBounds.Size);
        }
        finally
        {
            scopeSetting.Value = previousScope;
        }
    }

    [AvaloniaTheory]
    [InlineData(KeyModifiers.None)]
    [InlineData(KeyModifiers.Alt)]
    [InlineData(KeyModifiers.Alt | KeyModifiers.Shift)]
    public void ToleranceKeepsTheWandScopeFromTheClick(KeyModifiers modifiers)
    {
        var (tracker, layer) = CanvasWithANearlyIdenticalBlock();
        VecD seed = new(5.5, 5.5);
        VecD disconnectedMatch = new(11.5, 2.5);
        VecD similarColor = new(11.5, 11.5);
        VecD earlierSelection = new(2.5, 12.5);
        PaintIsland(disconnectedMatch, NearlyTheSame);
        PaintIsland(similarColor, new Color(255, 144, 0));

        bool alt = modifiers.HasFlag(KeyModifiers.Alt);
        bool add = modifiers.HasFlag(KeyModifiers.Shift);
        using VectorPath previous = new();
        if (add)
        {
            previous.AddRect(new RectD(2, 12, 1, 1));
        }
        Run(tracker, new SetSelection_Action(previous), new ChangeBoundary_Action());

        using DocumentViewModel document = new(tracker.Document, Guid.NewGuid());
        document.SetSelectedMember(document.StructureHelper.FindNode<IStructureMemberHandler>(layer));
        var wand = ViewModelMain.Current!.Services.GetRequiredService<IMagicWandToolHandler>();
        var tolerance = wand.Toolbar.GetSetting(nameof(MagicWandToolViewModel.Tolerance))!;

        wand.KeyChanged(false, add, alt, alt ? Key.LeftAlt : Key.None);
        document.EventInlet.OnCanvasLeftMouseButtonDown(PointerAt(document, seed, modifiers));
        document.Tools.UseMagicWandTool();
        document.EventInlet.OnCanvasLeftMouseButtonUp(seed);
        Dispatcher.UIThread.RunJobs();

        Assert.True(IsSelected(seed));
        Assert.Equal(alt, IsSelected(disconnectedMatch));
        Assert.False(IsSelected(similarColor));

        // The slider is changed after releasing Alt, as when moving from the canvas to the toolbar.
        wand.KeyChanged(false, false, false, Key.LeftAlt);
        document.EventInlet.OnCanvasMouseMove(PointerAt(document, seed));
        SetTolerance(0.025f);

        Assert.True(IsSelected(seed));
        Assert.Equal(alt, IsSelected(disconnectedMatch));
        Assert.Equal(alt, IsSelected(similarColor));
        Assert.Equal(add, IsSelected(earlierSelection));

        SetTolerance(0);
        Assert.Equal(alt, IsSelected(disconnectedMatch));
        Assert.False(IsSelected(similarColor));
        Assert.Equal(add, IsSelected(earlierSelection));

        document.Operations.TryStopToolLinkedExecutor();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(alt, IsSelected(disconnectedMatch));

        bool IsSelected(VecD point) => document.SelectionPathBindable.Contains((float)point.X, (float)point.Y);

        void SetTolerance(float value)
        {
            tolerance.Value = value;
            document.EventInlet.SettingsChanged(nameof(MagicWandToolViewModel.Tolerance), value);
            Dispatcher.UIThread.RunJobs();
        }

        void PaintIsland(VecD point, Color color)
        {
            VecI pixel = (VecI)point.Floor();
            using VectorPath path = new();
            path.AddRect(new RectD(pixel, VecI.One));
            Run(tracker, new SetSelection_Action(path),
                new FloodFill_Action(layer, pixel, color, false, 0f, FloodFillMode.Overlay, false, true, 0),
                new ChangeBoundary_Action());
        }
    }

    private static void ClickWand(DocumentViewModel document, VecD point)
    {
        document.EventInlet.OnCanvasLeftMouseButtonDown(PointerAt(document, point));
        document.Tools.UseMagicWandTool();
        document.EventInlet.OnCanvasLeftMouseButtonUp(point);
        document.Operations.TryStopToolLinkedExecutor();
        Dispatcher.UIThread.RunJobs();
    }

    private static MouseOnCanvasEventArgs PointerAt(DocumentViewModel document, VecD point,
        KeyModifiers modifiers = KeyModifiers.None) =>
        new(MouseButton.Left, PointerType.Mouse,
            new PointerInfo { PositionOnCanvas = point, Pressure = 1, IsLeftButtonPressed = true },
            modifiers, 1, new PointerPointProperties(), 1, document);

    private static void Select(DocumentChangeTracker tracker, Guid layer, VecI at, float tolerance) =>
        Run(tracker, new MagicWand_Action([layer], at, SelectionMode.New, tolerance, 0, true, string.Empty));

    private static VecD SelectionSize(DocumentChangeTracker tracker) =>
        tracker.Document.Selection.SelectionPath.TightBounds.Size;

    private static (DocumentChangeTracker Tracker, Guid Layer) CanvasWithANearlyIdenticalBlock()
    {
        DocumentChangeTracker tracker = new();
        Guid output = Guid.NewGuid();
        Guid layer = Guid.NewGuid();

        Run(tracker,
            new CreateNode_Action(typeof(OutputNode), output, Guid.Empty),
            new ResizeCanvas_Action(new VecI(CanvasSize, CanvasSize), ResizeAnchor.TopLeft),
            new CreateStructureMember_Action(output, layer, typeof(ImageLayerNode), Guid.Empty),
            new ChangeBoundary_Action());

        Run(tracker,
            new FloodFill_Action(layer, new VecI(0, 0), Surrounding, false, 0f, FloodFillMode.Overlay, false, true, 0),
            new ChangeBoundary_Action());

        using VectorPath block = new();
        block.AddRect(new RectD(4, 4, 4, 4));

        Run(tracker,
            new SetSelection_Action(block),
            new FloodFill_Action(layer, new VecI(5, 5), NearlyTheSame, false, 0f, FloodFillMode.Overlay, false, true, 0),
            new ChangeBoundary_Action());

        // The wand has to work against the pixels, not against a selection left lying around.
        Run(tracker, new SetSelection_Action(new VectorPath()), new ChangeBoundary_Action());

        return (tracker, layer);
    }

    private static void Run(DocumentChangeTracker tracker, params IAction[] actions) =>
        tracker.ProcessAll(actions.Select(action => (ActionSource.User, action)).ToList());
}
