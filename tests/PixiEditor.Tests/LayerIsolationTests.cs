using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using ChunkyImageLib.DataHolders;
using Drawie.Backend.Core.ColorsImpl;
using SamplingOptions = Drawie.Backend.Core.Surfaces.SamplingOptions;
using Drawie.Backend.Core.Vector;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument;
using PixiEditor.ChangeableDocument.Actions;
using PixiEditor.ChangeableDocument.Actions.Generated;
using PixiEditor.ChangeableDocument.Actions.Undo;
using PixiEditor.ChangeableDocument.Changeables.Graph.Interfaces;
using PixiEditor.ChangeableDocument.Changeables.Interfaces;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.ChangeableDocument.Changes.Drawing;
using PixiEditor.ChangeableDocument.Changes.Drawing.FloodFill;
using PixiEditor.ChangeableDocument.Enums;
using PixiEditor.ChangeableDocument.Helpers;
using PixiEditor.Helpers.Extensions;
using PixiEditor.Models.Handlers;
using PixiEditor.Models.Controllers.InputDevice;
using PixiEditor.Models.Position;
using PixiEditor.Models.DocumentModels.UpdateableChangeExecutors.Features;
using PixiEditor.ChangeableDocument.Rendering.ContextData;
using PixiEditor.ViewModels.Document;

namespace PixiEditor.Tests;

public class LayerIsolationTests : FullPixiEditorTest
{
    private static readonly Color Orange = new(255, 128, 0);
    private static readonly Color Green = new(0, 200, 0);

    private static void Run(DocumentChangeTracker tracker, params IAction[] actions) =>
        tracker.ProcessAll(actions.Select(action => (ActionSource.User, action)).ToList());

    private static (DocumentChangeTracker Tracker, Guid Top, Guid Bottom) TwoLayers()
    {
        DocumentChangeTracker tracker = new();
        Guid output = Guid.NewGuid(), top = Guid.NewGuid(), bottom = Guid.NewGuid();
        Run(tracker,
            new CreateNode_Action(typeof(OutputNode), output, Guid.Empty),
            new ResizeCanvas_Action(new VecI(16), ResizeAnchor.TopLeft),
            new CreateStructureMember_Action(output, bottom, typeof(ImageLayerNode), Guid.Empty),
            new CreateStructureMember_Action(output, top, typeof(ImageLayerNode), Guid.Empty),
            new ChangeBoundary_Action());
        FillBlock(tracker, bottom, new RectD(1, 1, 4, 4), Green);
        FillBlock(tracker, bottom, new RectD(4, 4, 4, 8), Orange);
        FillBlock(tracker, top, new RectD(8, 4, 4, 8), Orange);
        Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());
        return (tracker, top, bottom);
    }

    private static void FillBlock(DocumentChangeTracker tracker, Guid layer, RectD bounds, Color color)
    {
        using VectorPath selection = new();
        selection.AddRect(bounds);
        Run(tracker, new SetSelection_Action(selection),
            new FloodFill_Action(layer, (VecI)bounds.TopLeft, color, false, 0, FloodFillMode.Overlay, false, true, 0),
            new ChangeBoundary_Action());
    }

    private static Color[] Pixels(IReadOnlyDocument document, Guid layer)
    {
        var image = ((IReadOnlyImageNode)document.FindMemberOrThrow(layer)).GetLayerImageAtFrame(0);
        return Enumerable.Range(0, 256).Select(i => image.GetCommittedPixel(new VecI(i % 16, i / 16))).ToArray();
    }

    [Theory]
    [InlineData(false, FloodFillMode.Replace, 255)]
    [InlineData(true, FloodFillMode.Replace, 255)]
    [InlineData(false, FloodFillMode.Replace, 0)]
    [InlineData(true, FloodFillMode.Replace, 0)]
    [InlineData(false, FloodFillMode.Overlay, 255)]
    [InlineData(true, FloodFillMode.Overlay, 255)]
    public void ReferencingAllLayersNeverCopiesTheirUnfilledPixels(bool live, FloodFillMode mode, byte alpha)
    {
        var (tracker, top, bottom) = TwoLayers();
        using (tracker)
        {
            Color[] originalTop = Pixels(tracker.Document, top);
            Color[] originalBottom = Pixels(tracker.Document, bottom);
            Color color = new(20, 40, 200, alpha);
            if (live)
                Run(tracker, new FillArea_Action(top, new VecI(9, 6), new(color, true, 0, mode, true), false, 0),
                    new EndFillArea_Action(), new ChangeBoundary_Action());
            else
                Run(tracker, new FloodFill_Action(top, new VecI(9, 6), color, true, 0, mode, false, true, 0),
                    new ChangeBoundary_Action());

            Color[] filled = Pixels(tracker.Document, top);
            Assert.Equal(alpha, filled[6 * 16 + 9].A);
            // The reference has green artwork here; it must stay transparent in the destination.
            Assert.Equal(0, filled[2 * 16 + 2].A);
            Assert.Equal(originalBottom, Pixels(tracker.Document, bottom));
            Run(tracker, new Undo_Action());
            Assert.Equal(originalTop, Pixels(tracker.Document, top));
            Run(tracker, new Redo_Action());
            Assert.Equal(filled, Pixels(tracker.Document, top));
            Assert.Equal(originalBottom, Pixels(tracker.Document, bottom));
        }
    }

    [Fact]
    public void ShadingUsesOnlyTheTargetLayersColourBoundary()
    {
        var (tracker, top, bottom) = TwoLayers();
        using (tracker)
        {
            Color[] originalTop = Pixels(tracker.Document, top);
            Color[] originalBottom = Pixels(tracker.Document, bottom);
            ShadeParameters shade = new(new(180, 0, 2, ShadeFalloff.Hard, 1), 1,
                BlendMode.Multiply, Colors.Black, 0);
            Run(tracker, new ShadeRegion_Action(top, new VecI(9, 6), shade, false, 0),
                new EndShadeRegion_Action(), new ChangeBoundary_Action());
            Color[] shaded = Pixels(tracker.Document, top);
            // The lower layer extends the same colour to x=4, but the target starts at x=8.
            Assert.Equal(Colors.Black, shaded[6 * 16 + 8]);
            Assert.Equal(0, shaded[6 * 16 + 6].A);
            Assert.Equal(originalBottom, Pixels(tracker.Document, bottom));
            Run(tracker, new Undo_Action());
            Assert.Equal(originalTop, Pixels(tracker.Document, top));
            Run(tracker, new Redo_Action());
            Assert.Equal(shaded, Pixels(tracker.Document, top));
        }
    }

    [Theory]
    [InlineData(LayerEffectKind.Noise)]
    [InlineData(LayerEffectKind.MotionBlur)]
    [InlineData(LayerEffectKind.Glow)]
    public void LayerEffectsNeverChangeOtherLayers(LayerEffectKind kind)
    {
        var (tracker, top, bottom) = TwoLayers();
        using (tracker)
        {
            Color[] originalTop = Pixels(tracker.Document, top);
            Color[] originalBottom = Pixels(tracker.Document, bottom);
            Run(tracker, new ApplyLayerEffect_Action(top, LayerEffects.Defaults(kind), false, 0),
                new EndApplyLayerEffect_Action(), new ChangeBoundary_Action());
            Color[] changed = Pixels(tracker.Document, top);
            Assert.NotEqual(originalTop, changed);
            Assert.Equal(originalBottom, Pixels(tracker.Document, bottom));
            Run(tracker, new Undo_Action());
            Assert.Equal(originalTop, Pixels(tracker.Document, top));
            Run(tracker, new Redo_Action());
            Assert.Equal(changed, Pixels(tracker.Document, top));
            Assert.Equal(originalBottom, Pixels(tracker.Document, bottom));
        }
    }

    [AvaloniaTheory]
    [InlineData("Shade")]
    [InlineData("Fill")]
    [InlineData("Outline")]
    [InlineData("Gradient")]
    public void ChangingTheSelectedLayerFinishesTheOldLiveTool(string tool)
    {
        var (tracker, top, bottom) = TwoLayers();
        DocumentViewModel document = new(tracker.Document, Guid.NewGuid());
        document.SetSelectedMember(document.StructureHelper.FindNode<IStructureMemberHandler>(top));

        switch (tool)
        {
            case "Shade": document.Tools.UseShadeTool(); break;
            case "Fill": document.Tools.UseFloodFillTool(); break;
            case "Outline": document.Tools.UseOutlineTool(); break;
            case "Gradient": document.Tools.UseGradientFillTool(); break;
        }
        Assert.True(document.UpdateableChangeActive);
        document.SetSelectedMember(document.SelectedStructureMember!);
        Assert.True(document.UpdateableChangeActive);
        document.SetSelectedMember(document.StructureHelper.FindNode<IStructureMemberHandler>(bottom));
        Assert.False(document.UpdateableChangeActive);
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void ReducingNoiseCanRemoveTheLastPixelAndUndoRestoresIt()
    {
        var (tracker, top, bottom) = TwoLayers();
        using (tracker)
        {
            using VectorPath wholeCanvas = new();
            wholeCanvas.AddRect(new RectD(0, 0, 16, 16));
            Run(tracker, new ClearSelectedArea_Action(top, wholeCanvas, false, 0), new ChangeBoundary_Action());
            FillBlock(tracker, top, new RectD(8, 8, 1, 1), Orange);
            Color[] original = Pixels(tracker.Document, top);
            Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());
            Run(tracker, new ApplyLayerEffect_Action(top, LayerEffects.Defaults(LayerEffectKind.ReduceNoise), false, 0),
                new EndApplyLayerEffect_Action(), new ChangeBoundary_Action());
            Assert.All(Pixels(tracker.Document, top), color => Assert.Equal(0, color.A));
            Run(tracker, new Undo_Action());
            Assert.Equal(original, Pixels(tracker.Document, top));
        }
    }

    [Theory]
    [InlineData(LayerEffectKind.ZoomBlur)]
    [InlineData(LayerEffectKind.SpinBlur)]
    public void DefaultRadialBlursKeepArtworkAtTheCanvasCentre(LayerEffectKind kind)
    {
        byte[] rgba = new byte[16 * 16 * 4];
        for (int y = 4; y < 12; y++)
            for (int x = 4; x < 12; x++)
                rgba[(y * 16 + x) * 4 + 3] = 255;
        byte[] result = LayerEffects.Apply(rgba, 16, 16, LayerEffects.Defaults(kind));
        Assert.Equal(255, result[(8 * 16 + 8) * 4 + 3]);
        Assert.Equal(0, result[3]);
    }

    [AvaloniaFact]
    public void UndoMergeRestoresEachLayersPixelsAndIsolatedViewport()
    {
        var (tracker, top, bottom) = TwoLayers();
        using (tracker)
        {
            FillBlock(tracker, top, new RectD(6, 6, 4, 4), new Color(30, 80, 240, 139));
            Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());
            Color[] originalTop = Pixels(tracker.Document, top);
            Color[] originalBottom = Pixels(tracker.Document, bottom);

            using DocumentViewModel document = new(tracker.Document, Guid.NewGuid());
            Guid viewportId = Guid.NewGuid();
            VecI size = new(16);
            document.Operations.AddOrUpdateViewport(new ViewportInfo(0, size / 2, size, new ViewportData(),
                default, default, default, new RectD(VecD.Zero, size), "DEFAULT", SamplingOptions.Default,
                size, ChunkResolution.Full, viewportId, Delayed: false, IsScene: true,
                HighResRendering: false, InvalidateVisual: () => { }));
            Dispatcher.UIThread.RunJobs();

            byte[] originalSave = PixiEditor.Parser.PixiParser.V5.Serialize(document.ToSerializable());
            document.Operations.MergeStructureMembers([top, bottom], bottom);
            Dispatcher.UIThread.RunJobs();
            IReadOnlyDocument model = document.AccessInternalReadOnlyDocument();
            var merged = Assert.Single(model.NodeGraph.AllNodes.OfType<IReadOnlyImageNode>());
            VecI bottomOnly = new(2, 2);
            VecI topOnly = new(10, 6);
            var mergedImage = merged.GetLayerImageAtFrame(0);
            Assert.Equal(Green, mergedImage.GetCommittedPixel(bottomOnly));
            Assert.Equal(Orange, mergedImage.GetCommittedPixel(topOnly));

            document.Operations.Undo();
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(2, model.NodeGraph.AllNodes.OfType<IReadOnlyImageNode>().Count());
            Assert.Equal(originalTop, Pixels(model, top));
            Assert.Equal(originalBottom, Pixels(model, bottom));
            document.StructureHelper.FindNode<IStructureMemberHandler>(bottom)!.IsVisibleBindable = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, document.SceneTextures[viewportId].GetSrgbPixel(bottomOnly).A);
            Assert.Equal(Orange, document.SceneTextures[viewportId].GetSrgbPixel(topOnly));

            byte[] saved = PixiEditor.Parser.PixiParser.V5.Serialize(document.ToSerializable());
            using var originalFile = PixiEditor.Parser.PixiParser.V5.Deserialize(originalSave).ToDocument();
            using var restored = PixiEditor.Parser.PixiParser.V5.Deserialize(saved).ToDocument();
            IReadOnlyDocument originalFileModel = originalFile.AccessInternalReadOnlyDocument();
            IReadOnlyDocument savedModel = restored.AccessInternalReadOnlyDocument();
            Color[][] savedPixels = savedModel.NodeGraph.AllNodes.OfType<IReadOnlyImageNode>()
                .Select(layer => Pixels(savedModel, layer.Id)).ToArray();
            Assert.Equal(2, savedPixels.Length);
            foreach (var layer in originalFileModel.NodeGraph.AllNodes.OfType<IReadOnlyImageNode>())
            {
                Color[] expected = Pixels(originalFileModel, layer.Id);
                Assert.Contains(savedPixels, pixels => pixels.SequenceEqual(expected));
            }
        }
    }

    [AvaloniaFact]
    public void UndoMergeDownDoesNotBakePendingPixelsIntoTheRestoredLayer()
    {
        var (tracker, top, bottom) = TwoLayers();
        using (tracker)
        using (DocumentViewModel document = new(tracker.Document, Guid.NewGuid()))
        {
            IReadOnlyDocument model = document.AccessInternalReadOnlyDocument();
            Color[] originalTop = Pixels(model, top);
            Color[] originalBottom = Pixels(model, bottom);
            var topImage = ((ImageLayerNode)model.FindMemberOrThrow(top)).GetLayerImageAtFrame(0)!;
            var bottomImage = ((ImageLayerNode)model.FindMemberOrThrow(bottom)).GetLayerImageAtFrame(0)!;
            VecI bottomOnly = new(2, 2);

            // Simulate a preview that still has pixels queued on the top layer.
            topImage.EnqueueDrawCommitedChunkyImage(VecI.Zero, bottomImage);
            Assert.Equal(Green, topImage.GetMostUpToDatePixel(bottomOnly));
            Assert.Equal(0, topImage.GetCommittedPixel(bottomOnly).A);

            document.Operations.MergeStructureMembers([top, bottom], bottom);
            Dispatcher.UIThread.RunJobs();
            Assert.Single(model.NodeGraph.AllNodes.OfType<IReadOnlyImageNode>());

            document.Operations.Undo();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(originalTop, Pixels(model, top));
            Assert.Equal(originalBottom, Pixels(model, bottom));

            document.Operations.Redo();
            Dispatcher.UIThread.RunJobs();
            Assert.Single(model.NodeGraph.AllNodes.OfType<IReadOnlyImageNode>());

            document.Operations.Undo();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(originalTop, Pixels(model, top));
            Assert.Equal(originalBottom, Pixels(model, bottom));
        }
    }

    [AvaloniaFact]
    public void MergeDownFinishesLiveShadeBeforeDeletingItsLayer()
    {
        var (tracker, top, bottom) = TwoLayers();
        using (tracker)
        using (DocumentViewModel document = new(tracker.Document, Guid.NewGuid()))
        {
            document.SetSelectedMember(document.StructureHelper.FindNode<IStructureMemberHandler>(top));
            Color[] originalTop = Pixels(tracker.Document, top);
            Color[] originalBottom = Pixels(tracker.Document, bottom);
            VecD click = new(9, 6);
            MouseOnCanvasEventArgs pointer = new(MouseButton.Left, PointerType.Mouse,
                new PointerInfo { PositionOnCanvas = click, Pressure = 1, IsLeftButtonPressed = true },
                KeyModifiers.None, 1, new PointerPointProperties(), 1, document);
            document.EventInlet.OnCanvasMouseMove(pointer);
            document.EventInlet.OnCanvasLeftMouseButtonDown(pointer);
            document.Tools.UseShadeTool();
            document.EventInlet.OnCanvasLeftMouseButtonUp(click);
            Dispatcher.UIThread.RunJobs();
            Assert.True(document.UpdateableChangeActive);

            IReadOnlyDocument model = document.AccessInternalReadOnlyDocument();
            var topImage = ((IReadOnlyImageNode)model.FindMemberOrThrow(top)).GetLayerImageAtFrame(0);
            Color[] shaded = Enumerable.Range(0, 256).Select(i => topImage.GetMostUpToDatePixel(new VecI(i % 16, i / 16))).ToArray();
            Assert.NotEqual(originalTop, shaded);

            document.Operations.MergeStructureMembers([top, bottom], bottom);
            Dispatcher.UIThread.RunJobs();
            Assert.Single(model.NodeGraph.AllNodes.OfType<IReadOnlyImageNode>());

            document.Operations.Undo();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(shaded, Pixels(model, top));
            Assert.Equal(originalBottom, Pixels(model, bottom));

            document.Operations.Undo();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(originalTop, Pixels(model, top));
            Assert.Equal(originalBottom, Pixels(model, bottom));
        }
    }

    [AvaloniaFact]
    public void AShadeAngleDragRecordsOnlyItsReleasedAngle()
    {
        var (tracker, top, _) = TwoLayers();
        using VectorPath wholeCanvas = new();
        wholeCanvas.AddRect(new RectD(0, 0, 16, 16));
        Run(tracker, new SetSelection_Action(wholeCanvas), new ChangeBoundary_Action());
        DocumentViewModel document = new(tracker.Document, Guid.NewGuid());
        document.SetSelectedMember(document.StructureHelper.FindNode<IStructureMemberHandler>(top));

        MouseOnCanvasEventArgs At(VecD position) => new(MouseButton.Left, PointerType.Mouse,
            new PointerInfo { PositionOnCanvas = position, Pressure = 1, IsLeftButtonPressed = true },
            KeyModifiers.None, 1, new PointerPointProperties(), 1, document);

        void DragAngles(int start)
        {
            for (int angle = start; angle < start + 90; angle += 5)
            {
                double radians = angle * Math.PI / 180;
                document.EventInlet.OnCanvasMouseMove(At(new VecD(8 + 6 * Math.Cos(radians), 8 - 6 * Math.Sin(radians))));
                Assert.False(document.TryGetExecutorFeature<IMidChangeUndoableExecutor>()!.CanUndo);
            }
        }

        document.EventInlet.OnCanvasLeftMouseButtonDown(At(new VecD(8, 8)));
        document.Tools.UseShadeTool();
        DragAngles(0);
        document.EventInlet.OnCanvasLeftMouseButtonUp(new VecD(8, 2));
        var undo = document.TryGetExecutorFeature<IMidChangeUndoableExecutor>()!;
        // The first gesture creates the shade; undo should discard it, not replay its angles.
        Assert.False(undo.CanUndo);

        document.EventInlet.OnCanvasLeftMouseButtonDown(At(new VecD(8, 8)));
        document.Tools.UseShadeTool();
        DragAngles(180);
        document.EventInlet.OnCanvasLeftMouseButtonUp(new VecD(8, 14));
        Assert.True(undo.CanUndo);
        undo.OnMidChangeUndo();
        Assert.False(undo.CanUndo);
        document.Operations.TryStopToolLinkedExecutor();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void LayerPixelsStaySeparateThroughNativeSaveAndReload()
    {
        var (tracker, top, bottom) = TwoLayers();
        for (int i = 0; i < 4; i++)
        {
            Guid extraLayer = Guid.NewGuid();
            Run(tracker, new CreateStructureMember_Action(tracker.Document.NodeGraph.OutputNode!.Id,
                extraLayer, typeof(ImageLayerNode), Guid.Empty), new ChangeBoundary_Action());
            FillBlock(tracker, extraLayer, new RectD(i + 1, 14, 1, 1), new Color((byte)(40 * i), 30, 70));
        }
        Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());
        DocumentViewModel document = new(tracker.Document, Guid.NewGuid());
        Run(tracker, new FillArea_Action(top, new VecI(9, 6), new(Green, true, 0, FloodFillMode.Replace, true), false, 0),
            new EndFillArea_Action(), new ChangeBoundary_Action());
        byte[] saved = PixiEditor.Parser.PixiParser.V5.Serialize(document.ToSerializable());
        var restored = PixiEditor.Parser.PixiParser.V5.Deserialize(saved).ToDocument();
        var layers = restored.AccessInternalReadOnlyDocument().NodeGraph.AllNodes.OfType<IReadOnlyImageNode>().ToArray();
        Assert.Equal(6, layers.Length);
        foreach (var layer in tracker.Document.NodeGraph.AllNodes.OfType<IReadOnlyImageNode>())
        {
            Color[] expected = Pixels(tracker.Document, layer.Id);
            Assert.Contains(layers, restoredLayer => Pixels(restored.AccessInternalReadOnlyDocument(), restoredLayer.Id)
                .SequenceEqual(expected));
        }
        Assert.Single(layers.Where(layer => layer.GetLayerImageAtFrame(0).GetCommittedPixel(new VecI(2, 2)).A != 0));
    }
}
