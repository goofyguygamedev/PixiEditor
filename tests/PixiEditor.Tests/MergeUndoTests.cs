using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Backend.Core.Vector;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument;
using PixiEditor.ChangeableDocument.Actions;
using PixiEditor.ChangeableDocument.Actions.Generated;
using PixiEditor.ChangeableDocument.Actions.Undo;
using PixiEditor.ChangeableDocument.Changeables.Graph.Interfaces;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.ChangeableDocument.Changeables.Interfaces;
using PixiEditor.ChangeableDocument.Enums;
using Drawie.Backend.Core;
using Drawie.Backend.Core.Surfaces;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Backend.Core.Surfaces.PaintImpl;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.Models.Handlers;
using PixiEditor.Parser.Graph;
using PixiEditor.ViewModels.Document;

namespace PixiEditor.Tests;

/// <summary>
/// Merge Down followed by Ctrl+Z. The fault these guard: undo put both layer rows back but left
/// the upper layer's pixels baked into the lower one, so the artwork was permanently merged even
/// though history said it was not.
/// </summary>
public class MergeUndoTests : FullPixiEditorTest
{
    private const int Size = 16;
    private static readonly Color Orange = new(255, 128, 0);
    private static readonly Color Green = new(0, 200, 0);

    private static void Run(DocumentChangeTracker tracker, params IAction[] actions) =>
        tracker.ProcessAll(actions.Select(action => (ActionSource.User, action)).ToList());

    private static (DocumentChangeTracker Tracker, Guid Output, Guid Top, Guid Bottom) TwoLayers()
    {
        DocumentChangeTracker tracker = new();
        Guid output = Guid.NewGuid(), top = Guid.NewGuid(), bottom = Guid.NewGuid();
        Run(tracker,
            new CreateNode_Action(typeof(OutputNode), output, Guid.Empty),
            new ResizeCanvas_Action(new VecI(Size), ResizeAnchor.TopLeft),
            new CreateStructureMember_Action(output, bottom, typeof(ImageLayerNode), Guid.Empty),
            new CreateStructureMember_Action(output, top, typeof(ImageLayerNode), Guid.Empty),
            new ChangeBoundary_Action());
        FillBlock(tracker, bottom, new RectD(1, 1, 4, 4), Green);
        FillBlock(tracker, top, new RectD(9, 9, 4, 4), Orange);
        Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());
        return (tracker, output, top, bottom);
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
        return Enumerable.Range(0, Size * Size)
            .Select(i => image.GetCommittedPixel(new VecI(i % Size, i / Size))).ToArray();
    }

    private static int OpaqueCount(Color[] pixels) => pixels.Count(p => p.A != 0);

    /// <summary>
    /// The exact action sequence DocumentOperationsModule.MergeStructureMembers queues for a
    /// Merge Down: create the result layer, name it, combine onto it, delete both sources, all
    /// inside one change block.
    /// </summary>
    private static void MergeDown(DocumentChangeTracker tracker, Guid output, Guid top, Guid bottom, Guid merged)
    {
        Run(tracker,
            new CreateStructureMember_Action(output, merged, typeof(ImageLayerNode), Guid.Empty),
            new StructureMemberName_Action(merged, "Bottom"),
            new CombineStructureMembersOnto_Action(new HashSet<Guid> { top, bottom }, merged),
            new DeleteStructureMember_Action(top),
            new DeleteStructureMember_Action(bottom),
            new ChangeBoundary_Action());
    }

    [AvaloniaFact]
    public void UndoingAMergeDownLeavesBothLayersExactlyAsTheyWere()
    {
        var (tracker, output, top, bottom) = TwoLayers();
        using (tracker)
        {
            Color[] originalTop = Pixels(tracker.Document, top);
            Color[] originalBottom = Pixels(tracker.Document, bottom);

            // Sanity: the two layers start with disjoint, non-empty artwork.
            Assert.Equal(16, OpaqueCount(originalTop));
            Assert.Equal(16, OpaqueCount(originalBottom));

            MergeDown(tracker, output, top, bottom, Guid.NewGuid());
            Run(tracker, new Undo_Action());

            Assert.NotNull(tracker.Document.FindMember(top));
            Assert.NotNull(tracker.Document.FindMember(bottom));

            Color[] restoredTop = Pixels(tracker.Document, top);
            Color[] restoredBottom = Pixels(tracker.Document, bottom);

            Assert.Equal(16, OpaqueCount(restoredBottom));
            Assert.Equal(16, OpaqueCount(restoredTop));
            Assert.Equal(originalBottom, restoredBottom);
            Assert.Equal(originalTop, restoredTop);
        }
    }

    private static (DocumentChangeTracker Tracker, Guid Output, Guid[] Layers) Layers(int count)
    {
        DocumentChangeTracker tracker = new();
        Guid output = Guid.NewGuid();
        Guid[] layers = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        List<IAction> actions = new()
        {
            new CreateNode_Action(typeof(OutputNode), output, Guid.Empty),
            new ResizeCanvas_Action(new VecI(Size), ResizeAnchor.TopLeft),
        };
        // Created bottom first, so each new member is inserted above the previous one.
        actions.AddRange(layers.Select(l => new CreateStructureMember_Action(output, l, typeof(ImageLayerNode), Guid.Empty)));
        actions.Add(new ChangeBoundary_Action());
        Run(tracker, actions.ToArray());
        return (tracker, output, layers);
    }

    private static void AssertRestored(DocumentChangeTracker tracker, (Guid Id, Color[] Pixels)[] expected)
    {
        foreach ((Guid id, Color[] pixels) in expected)
        {
            Assert.NotNull(tracker.Document.FindMember(id));
            Assert.Equal(pixels, Pixels(tracker.Document, id));
        }
    }

    [AvaloniaFact]
    public void UndoingAMergeOfOverlappingArtworkLeavesBothLayersAlone()
    {
        var (tracker, output, top, bottom) = TwoLayers();
        using (tracker)
        {
            // Overlapping blocks: the merged pixel at the overlap is the top layer's, so a
            // restore that reads the merge back would be visible in the lower layer.
            FillBlock(tracker, bottom, new RectD(4, 4, 6, 6), Green);
            FillBlock(tracker, top, new RectD(6, 6, 6, 6), Orange);
            Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());

            var expected = new[] { (top, Pixels(tracker.Document, top)), (bottom, Pixels(tracker.Document, bottom)) };
            MergeDown(tracker, output, top, bottom, Guid.NewGuid());
            Run(tracker, new Undo_Action());
            AssertRestored(tracker, expected);
        }
    }

    [AvaloniaFact]
    public void UndoingAMergeOfTheMiddleLayerLeavesTheLayerAboveAlone()
    {
        var (tracker, output, layers) = Layers(3);
        using (tracker)
        {
            Guid bottom = layers[0], middle = layers[1], top = layers[2];
            FillBlock(tracker, bottom, new RectD(1, 1, 3, 3), Green);
            FillBlock(tracker, middle, new RectD(6, 6, 3, 3), Orange);
            FillBlock(tracker, top, new RectD(11, 11, 3, 3), Green);
            Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());

            var expected = layers.Select(l => (l, Pixels(tracker.Document, l))).ToArray();
            MergeDown(tracker, output, middle, bottom, Guid.NewGuid());
            Run(tracker, new Undo_Action());
            AssertRestored(tracker, expected);
        }
    }

    [AvaloniaFact]
    public void UndoingAMergeWithASelectionActiveLeavesBothLayersAlone()
    {
        var (tracker, output, top, bottom) = TwoLayers();
        using (tracker)
        {
            using VectorPath selection = new();
            selection.AddRect(new RectD(0, 0, 8, 8));
            Run(tracker, new SetSelection_Action(selection), new ChangeBoundary_Action());

            var expected = new[] { (top, Pixels(tracker.Document, top)), (bottom, Pixels(tracker.Document, bottom)) };
            MergeDown(tracker, output, top, bottom, Guid.NewGuid());
            Run(tracker, new Undo_Action());
            AssertRestored(tracker, expected);
        }
    }

    [AvaloniaFact]
    public void RedoingAndUndoingAMergeAgainLeavesBothLayersAlone()
    {
        var (tracker, output, top, bottom) = TwoLayers();
        using (tracker)
        {
            var expected = new[] { (top, Pixels(tracker.Document, top)), (bottom, Pixels(tracker.Document, bottom)) };
            MergeDown(tracker, output, top, bottom, Guid.NewGuid());
            Run(tracker, new Undo_Action());
            Run(tracker, new Redo_Action());
            Run(tracker, new Undo_Action());
            AssertRestored(tracker, expected);
        }
    }

    [AvaloniaFact]
    public void UndoingAMergeWhoseTargetClipsToTheLayerBelowLeavesEveryLayerAlone()
    {
        var (tracker, output, layers) = Layers(3);
        using (tracker)
        {
            Guid bottom = layers[0], middle = layers[1], top = layers[2];
            FillBlock(tracker, bottom, new RectD(1, 1, 3, 3), Green);
            FillBlock(tracker, middle, new RectD(6, 6, 3, 3), Orange);
            FillBlock(tracker, top, new RectD(11, 11, 3, 3), Green);
            Run(tracker, new StructureMemberClipToMemberBelow_Action(true, middle), new ChangeBoundary_Action());
            Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());

            var expected = layers.Select(l => (l, Pixels(tracker.Document, l))).ToArray();
            MergeDown(tracker, output, top, middle, Guid.NewGuid());
            Run(tracker, new Undo_Action());
            AssertRestored(tracker, expected);
        }
    }

    [AvaloniaFact]
    public void UndoingAMergeOfAClippedLayerLeavesEveryLayerAlone()
    {
        var (tracker, output, layers) = Layers(3);
        using (tracker)
        {
            Guid bottom = layers[0], middle = layers[1], top = layers[2];
            FillBlock(tracker, bottom, new RectD(1, 1, 3, 3), Green);
            FillBlock(tracker, middle, new RectD(6, 6, 3, 3), Orange);
            FillBlock(tracker, top, new RectD(11, 11, 3, 3), Green);
            Run(tracker, new StructureMemberClipToMemberBelow_Action(true, top), new ChangeBoundary_Action());
            Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());

            var expected = layers.Select(l => (l, Pixels(tracker.Document, l))).ToArray();
            MergeDown(tracker, output, top, middle, Guid.NewGuid());
            Run(tracker, new Undo_Action());
            AssertRestored(tracker, expected);
        }
    }

    [AvaloniaFact]
    public void UndoingAMergeOfLayersWithTheirOwnBlendModesLeavesBothLayersAlone()
    {
        var (tracker, output, top, bottom) = TwoLayers();
        using (tracker)
        {
            Run(tracker, new StructureMemberBlendMode_Action(PixiEditor.ChangeableDocument.Enums.BlendMode.Multiply, top),
                new StructureMemberOpacity_Action(bottom, 0.5f), new ChangeBoundary_Action());

            var expected = new[] { (top, Pixels(tracker.Document, top)), (bottom, Pixels(tracker.Document, bottom)) };
            MergeDown(tracker, output, top, bottom, Guid.NewGuid());
            Run(tracker, new Undo_Action());
            AssertRestored(tracker, expected);
        }
    }

    [AvaloniaFact]
    public void UndoingTwoStackedMergesOneAtATimeLeavesEveryLayerAlone()
    {
        var (tracker, output, layers) = Layers(3);
        using (tracker)
        {
            Guid bottom = layers[0], middle = layers[1], top = layers[2];
            FillBlock(tracker, bottom, new RectD(1, 1, 3, 3), Green);
            FillBlock(tracker, middle, new RectD(6, 6, 3, 3), Orange);
            FillBlock(tracker, top, new RectD(11, 11, 3, 3), Green);
            Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());

            var expected = layers.Select(l => (l, Pixels(tracker.Document, l))).ToArray();

            Guid firstMerged = Guid.NewGuid();
            MergeDown(tracker, output, top, middle, firstMerged);
            MergeDown(tracker, output, firstMerged, bottom, Guid.NewGuid());
            Run(tracker, new Undo_Action());
            Run(tracker, new Undo_Action());
            AssertRestored(tracker, expected);
        }
    }

    [AvaloniaFact]
    public void UndoingAMergeTakenWhileAFillWasStillLiveLeavesBothLayersAlone()
    {
        var (tracker, output, top, bottom) = TwoLayers();
        using (tracker)
        {
            var expected = new[] { (top, Pixels(tracker.Document, top)), (bottom, Pixels(tracker.Document, bottom)) };

            using VectorPath selection = new();
            selection.AddRect(new RectD(2, 10, 4, 4));
            Run(tracker, new SetSelection_Action(selection), new ChangeBoundary_Action());

            // A live fill that has previewed but never been committed. Its pixels are on screen,
            // so the merge must take them, but they were never artwork on the source layer.
            Run(tracker, new FillArea_Action(top, new VecI(3, 11),
                new(Orange, true, 0, FloodFillMode.Overlay, true), false, 0));

            MergeDown(tracker, output, top, bottom, Guid.NewGuid());
            Run(tracker, new Undo_Action());
            AssertRestored(tracker, expected);
        }
    }

    private const int BigSize = 600;

    private static (DocumentChangeTracker Tracker, Guid Output, Guid Top, Guid Bottom) TwoBigLayers()
    {
        DocumentChangeTracker tracker = new();
        Guid output = Guid.NewGuid(), top = Guid.NewGuid(), bottom = Guid.NewGuid();
        Run(tracker,
            new CreateNode_Action(typeof(OutputNode), output, Guid.Empty),
            new ResizeCanvas_Action(new VecI(BigSize), ResizeAnchor.TopLeft),
            new CreateStructureMember_Action(output, bottom, typeof(ImageLayerNode), Guid.Empty),
            new CreateStructureMember_Action(output, top, typeof(ImageLayerNode), Guid.Empty),
            new ChangeBoundary_Action());
        return (tracker, output, top, bottom);
    }

    /// <summary>Probes spread over the nine chunks a 600px canvas is made of.</summary>
    private static readonly VecI[] Probes = (from cy in new[] { 0, 1, 2 }
        from cx in new[] { 0, 1, 2 }
        from dx in new[] { 10, 120 }
        from dy in new[] { 10, 120 }
        select new VecI(cx * 256 + dx, cy * 256 + dy)).Where(p => p.X < BigSize && p.Y < BigSize).ToArray();

    private static Color[] ProbePixels(IReadOnlyDocument document, Guid layer)
    {
        var image = ((IReadOnlyImageNode)document.FindMemberOrThrow(layer)).GetLayerImageAtFrame(0);
        return Probes.Select(image.GetCommittedPixel).ToArray();
    }

    [AvaloniaFact]
    public void UndoingAMergeDownAcrossSeveralChunksLeavesBothLayersExactlyAsTheyWere()
    {
        // The 16px cases all sit inside a single chunk. Real artwork spans many, and the merge
        // snapshots and restores chunk by chunk.
        var (tracker, output, top, bottom) = TwoBigLayers();
        using (tracker)
        {
            FillBlock(tracker, bottom, new RectD(20, 20, 200, 200), Green);
            FillBlock(tracker, bottom, new RectD(300, 300, 100, 100), Green);
            FillBlock(tracker, top, new RectD(400, 400, 150, 150), Orange);
            FillBlock(tracker, top, new RectD(30, 300, 80, 80), Orange);
            Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());

            Color[] originalTop = ProbePixels(tracker.Document, top);
            Color[] originalBottom = ProbePixels(tracker.Document, bottom);
            Assert.Contains(originalTop, c => c.A != 0);
            Assert.Contains(originalBottom, c => c.A != 0);

            MergeDown(tracker, output, top, bottom, Guid.NewGuid());
            Run(tracker, new Undo_Action());

            Assert.NotNull(tracker.Document.FindMember(top));
            Assert.NotNull(tracker.Document.FindMember(bottom));
            Assert.Equal(originalBottom, ProbePixels(tracker.Document, bottom));
            Assert.Equal(originalTop, ProbePixels(tracker.Document, top));
        }
    }

    [AvaloniaFact]
    public void UndoingAMergeDownOfLayersSmallerThanTheCanvasLeavesBothLayersExactlyAsTheyWere()
    {
        var (tracker, output, top, bottom) = TwoBigLayers();
        using (tracker)
        {
            // Artwork only in the first chunk, so the layers' committed extent is far smaller
            // than the canvas the merge renders at.
            FillBlock(tracker, bottom, new RectD(10, 10, 60, 60), Green);
            FillBlock(tracker, top, new RectD(100, 100, 60, 60), Orange);
            Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());

            Color[] originalTop = ProbePixels(tracker.Document, top);
            Color[] originalBottom = ProbePixels(tracker.Document, bottom);

            MergeDown(tracker, output, top, bottom, Guid.NewGuid());
            Run(tracker, new Undo_Action());

            Assert.Equal(originalBottom, ProbePixels(tracker.Document, bottom));
            Assert.Equal(originalTop, ProbePixels(tracker.Document, top));
        }
    }

    private static Surface BlockSurface(RectD block, Color color)
    {
        Surface surface = new(new VecI(Size));
        using Paint paint = new() { Color = color, BlendMode = Drawie.Backend.Core.Surfaces.BlendMode.Src };
        surface.DrawingSurface.Canvas.DrawRect(block, paint);
        return surface;
    }

    /// <summary>A real document view model with a top layer stacked over a bottom one.</summary>
    private static DocumentViewModel TwoLayerDocument() =>
        DocumentViewModel.Build(b => b.WithSize(Size, Size)
            .WithGraph(g =>
            {
                g.WithImageLayerNode("Bottom", BlockSurface(new RectD(1, 1, 4, 4), Green),
                    ColorSpace.CreateSrgb(), out int bottomId);
                g.WithImageLayerNode("Top", BlockSurface(new RectD(9, 9, 4, 4), Orange),
                    ColorSpace.CreateSrgb(), out int topId);
                g.AllNodes[topId - 1].WithConnections(
                [
                    new PropertyConnection
                    {
                        OutputNodeId = bottomId,
                        OutputPropertyName = RenderNode.OutputPropertyName,
                        InputPropertyName = "Background"
                    }
                ]);
                g.WithOutputNode(topId, RenderNode.OutputPropertyName);
            }));

    private static Guid MemberNamed(DocumentViewModel document, string name) =>
        document.StructureHelper.GetAllMembers().OfType<ILayerHandler>()
            .First(m => m.NodeNameBindable == name).Id;

    /// <summary>
    /// The whole command path: DocumentOperationsModule queues the merge in one change block
    /// through the ActionAccumulator, and Undo goes back through DocumentOperationsModule too.
    /// </summary>
    [AvaloniaFact]
    public void UndoingAMergeDownThroughTheRealCommandPathLeavesBothLayersAlone()
    {
        DocumentViewModel document = TwoLayerDocument();
        Guid top = MemberNamed(document, "Top"), bottom = MemberNamed(document, "Bottom");

        Color[] originalTop = Pixels(document.AccessInternalReadOnlyDocument(), top);
        Color[] originalBottom = Pixels(document.AccessInternalReadOnlyDocument(), bottom);
        Assert.Equal(16, OpaqueCount(originalTop));
        Assert.Equal(16, OpaqueCount(originalBottom));

        document.Operations.MergeStructureMembers([top, bottom], bottom);
        Dispatcher.UIThread.RunJobs();

        document.Operations.Undo();
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(document.StructureHelper.Find(top));
        Assert.NotNull(document.StructureHelper.Find(bottom));
        Assert.Equal(originalBottom, Pixels(document.AccessInternalReadOnlyDocument(), bottom));
        Assert.Equal(originalTop, Pixels(document.AccessInternalReadOnlyDocument(), top));
    }

    [AvaloniaFact]
    public void RedoingAndUndoingAMergeDownThroughTheRealCommandPathLeavesBothLayersAlone()
    {
        DocumentViewModel document = TwoLayerDocument();
        Guid top = MemberNamed(document, "Top"), bottom = MemberNamed(document, "Bottom");

        Color[] originalTop = Pixels(document.AccessInternalReadOnlyDocument(), top);
        Color[] originalBottom = Pixels(document.AccessInternalReadOnlyDocument(), bottom);

        document.Operations.MergeStructureMembers([top, bottom], bottom);
        Dispatcher.UIThread.RunJobs();
        document.Operations.Undo();
        Dispatcher.UIThread.RunJobs();
        document.Operations.Redo();
        Dispatcher.UIThread.RunJobs();
        document.Operations.Undo();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(originalBottom, Pixels(document.AccessInternalReadOnlyDocument(), bottom));
        Assert.Equal(originalTop, Pixels(document.AccessInternalReadOnlyDocument(), top));
    }

    /// <summary>
    /// Merge with above. The members go in the other order and the layer kept is the upper one,
    /// which changes the order the two deletes are snapshotted and reverted in.
    /// </summary>
    [AvaloniaFact]
    public void UndoingAMergeWithAboveLeavesBothLayersAlone()
    {
        var (tracker, output, top, bottom) = TwoLayers();
        using (tracker)
        {
            var expected = new[] { (top, Pixels(tracker.Document, top)), (bottom, Pixels(tracker.Document, bottom)) };

            Run(tracker,
                new CreateStructureMember_Action(output, Guid.NewGuid(), typeof(ImageLayerNode), Guid.Empty),
                new ChangeBoundary_Action());
            Run(tracker, new Undo_Action());

            Guid merged = Guid.NewGuid();
            Run(tracker,
                new CreateStructureMember_Action(output, merged, typeof(ImageLayerNode), Guid.Empty),
                new StructureMemberName_Action(merged, "Top"),
                new CombineStructureMembersOnto_Action(new HashSet<Guid> { bottom, top }, merged),
                new DeleteStructureMember_Action(bottom),
                new DeleteStructureMember_Action(top),
                new ChangeBoundary_Action());
            Run(tracker, new Undo_Action());

            AssertRestored(tracker, expected);
        }
    }

    /// <summary>
    /// Merge all selected layers: no layer is named as the one to keep, and three members go in
    /// at once rather than a pair.
    /// </summary>
    [AvaloniaFact]
    public void UndoingAMergeOfEverySelectedLayerLeavesThemAllAlone()
    {
        var (tracker, output, layers) = Layers(3);
        using (tracker)
        {
            FillBlock(tracker, layers[0], new RectD(1, 1, 3, 3), Green);
            FillBlock(tracker, layers[1], new RectD(6, 6, 3, 3), Orange);
            FillBlock(tracker, layers[2], new RectD(11, 11, 3, 3), Green);
            Run(tracker, new ClearSelection_Action(), new ChangeBoundary_Action());

            var expected = layers.Select(l => (l, Pixels(tracker.Document, l))).ToArray();

            Guid merged = Guid.NewGuid();
            Run(tracker,
                new CreateStructureMember_Action(output, merged, typeof(ImageLayerNode), Guid.Empty),
                new StructureMemberName_Action(merged, "Merged"),
                new CombineStructureMembersOnto_Action(layers.ToHashSet(), merged),
                new DeleteStructureMember_Action(layers[2]),
                new DeleteStructureMember_Action(layers[1]),
                new DeleteStructureMember_Action(layers[0]),
                new ChangeBoundary_Action());
            Run(tracker, new Undo_Action());

            AssertRestored(tracker, expected);
        }
    }
}
