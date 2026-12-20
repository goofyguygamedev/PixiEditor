using System.Reflection;
using Avalonia.Headless.XUnit;
using ChunkyImageLib;
using ChunkyImageLib.DataHolders;
using Drawie.Backend.Core;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Backend.Core.ColorsImpl.Paintables;
using Drawie.Backend.Core.Surfaces;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument;
using PixiEditor.ChangeableDocument.Actions;
using PixiEditor.ChangeableDocument.Actions.Generated;
using PixiEditor.ChangeableDocument.Changeables;
using PixiEditor.ChangeableDocument.Changeables.Brushes;
using PixiEditor.ChangeableDocument.Changeables.Graph;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.Brushes;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.Shapes.Data;
using PixiEditor.ChangeableDocument.Rendering;
using PixiEditor.ChangeableDocument.Rendering.ContextData;

namespace PixiEditor.Tests;

/// <summary>
/// Covers what a stroke costs the brush engine, which is what a fast stroke lagging behind the
/// cursor is made of. The engine lays one dab per pixel travelled, so anything done per dab is
/// done hundreds of times for one flick of the hand.
/// </summary>
public class BrushStrokeCostTests : FullPixiEditorTest
{
    private const int Side = 512;

    [AvaloniaFact]
    public void TheGraphIsHashedOncePerBatchOfDabsRatherThanOncePerDab()
    {
        // The fault this guards. The sample-texture requirements are worked out once and kept, but
        // the kept copy was checked against a hash of the whole graph on every dab - four hundred
        // hashes to lay one fast stroke, and the largest avoidable cost in it.
        (BrushEngine engine, int dabs) = Stroke(new VecD(50, 50), new VecD(450, 450));

        Assert.True(dabs > 300, $"only {dabs} dabs, so this says nothing about the per-dab path");
        Assert.True(engine.GraphHashChecks <= 2,
            $"the graph was hashed {engine.GraphHashChecks} times for {dabs} dabs");
    }

    [AvaloniaFact]
    public void TheBrushOutlineIsHashedOncePerBatchOfDabsRatherThanOncePerDab()
    {
        // Hashing an outline walks every point of it, and a 60px pixel circle has four hundred.
        (BrushEngine engine, int dabs) = Stroke(new VecD(50, 50), new VecD(450, 450));

        Assert.True(dabs > 300, $"only {dabs} dabs, so this says nothing about the per-dab path");
        Assert.True(engine.ShapeHashChecks <= 2,
            $"the outline was hashed {engine.ShapeHashChecks} times for {dabs} dabs");
    }

    [AvaloniaFact]
    public void TheWholeBrushDoesNotHashItsOutlineForEveryDab()
    {
        // The engine stopping is not enough: the brush output node hashed the outline as well, just
        // to ask whether it had anything to do.
        CountingShape shape = new(new VecD(0, 0), new VecD(40, 40));
        (NodeGraph graph, BrushOutputNode brush) = Graph(width: 40, spacing: 0);
        brush.VectorShape.NonOverridenValue = shape;

        int dabs = Stroke([new VecD(50, 50), new VecD(450, 450)], graph, brush, 40).Dabs;

        Assert.True(dabs > 300, $"only {dabs} dabs, so this says nothing about the per-dab path");
        Assert.True(shape.Hashes < dabs / 10, $"the outline was hashed {shape.Hashes} times for {dabs} dabs");
    }

    [AvaloniaFact]
    public void ABrushThatSamplesTheCanvasRunsItsContentOncePerDab()
    {
        // The fault this guards. To learn the outline to sample under, the engine ran the whole brush,
        // every blur and filter in it, and then ran it all again to paint.
        (NodeGraph graph, BrushOutputNode brush) = Graph(width: 40, spacing: 0);
        StrokeInfoNode stroke = new();
        CountingNode content = new();
        graph.AddNode(stroke);
        graph.AddNode(content);
        stroke.TargetSampleTexture.ConnectTo(content.Input);
        content.Output.ConnectTo(brush.Content);

        int dabs = Stroke([new VecD(50, 50), new VecD(450, 450)], graph, brush, 40).Dabs;

        Assert.True(dabs > 300, $"only {dabs} dabs, so this says nothing about the per-dab path");
        Assert.InRange(content.Runs, dabs, dabs + 2);
        Assert.Equal(0, content.RunsWithoutASample);
    }

    [AvaloniaFact]
    public void ANestedBrushHandsOutWhatItsOutputNodeHolds()
    {
        (NodeGraph inner, BrushOutputNode brush) = Graph(width: 40, spacing: 25);
        using Document document = new() { Size = new VecI(64, 64) };
        inner.RemoveNode(brush);
        document.NodeGraph.AddNode(brush);
        document.NodeGraph.AddNode(new OutputNode());

        using NestedDocumentNode nested = new();
        nested.NestedDocument.NonOverridenValue = new DocumentReference(null, Guid.NewGuid(), document);
        OutputProperty spacing = nested.OutputProperties.Single(x => x.InternalPropertyName.EndsWith("_Spacing"));
        using MathNode reader = new();
        spacing.ConnectTo(reader.X);

        foreach (float value in new[] { 25f, 60f })
        {
            brush.Spacing.NonOverridenValue = value;
            nested.Execute(new RenderContext(null, 0, ChunkResolution.Full, document.Size, document.Size,
                document.ProcessingColorSpace, SamplingOptions.Default, document.NodeGraph) { FullRerender = true });
            Assert.Equal(value, spacing.Value);
        }
    }

    [AvaloniaFact]
    public void APassAfterOneThatRanOutOfTimeStillGetsItsFullBudget()
    {
        // The fault this guards. A pass that overran left the next a deadline already gone by, so
        // every pass after it laid one dab. The stroke trailed thousands of dabs behind the cursor
        // and the rest were laid in one freeze when the pen was lifted.
        (NodeGraph graph, BrushOutputNode brush) = Graph(width: 10, spacing: 0);
        BrushData data = new(graph, brush.Id) { StrokeWidth = 10 };
        EditorData colors = new(Colors.Red, Colors.White);

        using Document document = new() { Size = new VecI(Side, Side) };
        ImageLayerNode layer = new(document.Size, document.ProcessingColorSpace);
        document.NodeGraph.AddNode(layer);
        using DocumentChangeTracker tracker = new(document);

        LineBasedPen_Action To(VecD point) =>
            new(layer.Id, point, 10, false, data, false, 0, default, default, colors);

        tracker.Enqueue([(ActionSource.User, To(new VecD(20, 20))), (ActionSource.User, To(new VecD(480, 480)))]);
        tracker.ProcessFor(TimeSpan.Zero, out _);
        tracker.ProcessFor(TimeSpan.Zero, out _);
        int before = Dabs(tracker);

        tracker.Enqueue([(ActionSource.User, To(new VecD(480, 480)))]);
        tracker.ProcessFor(TimeSpan.FromSeconds(5), out _);
        int laid = Dabs(tracker) - before;

        Assert.True(laid > 300, $"a pass with five seconds to spare laid {laid} dabs");
        tracker.ProcessAll([(ActionSource.User, new EndLineBasedPen_Action())]);
    }

    private static int Dabs(DocumentChangeTracker tracker)
    {
        const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        object change = typeof(DocumentChangeTracker).GetField("activeUpdateableChange", hidden)!.GetValue(tracker)!;
        return ((BrushEngine)change.GetType().GetField("engine", hidden)!.GetValue(change)!).StampCount;
    }

    [AvaloniaFact]
    public void DabsFollowTheDistanceTravelledNotTheNumberOfPointerEvents()
    {
        // Which is why a flick lags where a slow drag of the same length does not: the work is the
        // same, but it all arrives in one event instead of being spread over forty.
        (BrushEngine _, int inOneJump) = Stroke(new VecD(50, 50), new VecD(450, 450));

        VecD[] slow = new VecD[41];
        for (int i = 0; i < slow.Length; i++)
        {
            slow[i] = new VecD(50 + (i * 10), 50 + (i * 10));
        }

        (BrushEngine _, int inManySteps) = Stroke(slow);

        Assert.Equal(inManySteps, inOneJump);
    }

    [AvaloniaFact]
    public void ABrushWithSpacingLaysFarFewerDabs()
    {
        // The artist's own lever on this, and the only one that does not change what the stroke
        // looks like for someone who has not asked for it: a dab every quarter of the brush's
        // width instead of every pixel.
        (BrushEngine _, int everyPixel) = Stroke([new VecD(50, 50), new VecD(450, 450)], spacing: 0);
        (BrushEngine _, int spaced) = Stroke([new VecD(50, 50), new VecD(450, 450)], spacing: 25);

        Assert.True(spaced * 4 < everyPixel, $"{spaced} dabs against {everyPixel}");
    }

    private static (BrushEngine Engine, int Dabs) Stroke(VecD from, VecD to) => Stroke([from, to]);

    private static (BrushEngine Engine, int Dabs) Stroke(VecD[] path, float spacing = 0, float width = 40)
    {
        (NodeGraph graph, BrushOutputNode brush) = Graph(width, spacing);
        return Stroke(path, graph, brush, width);
    }

    private static (BrushEngine Engine, int Dabs) Stroke(VecD[] path, NodeGraph graph, BrushOutputNode brush,
        float width)
    {
        using ChunkyImage image = new(new VecI(Side, Side));
        BrushData data = new(graph, brush.Id) { StrokeWidth = width };

        List<RecordedPoint> points = [];
        foreach (VecD point in path)
        {
            points.Add(new RecordedPoint(point,
                new PointerInfo(point, 1, 0, VecD.Zero, new VecD(0, 1), 1, true, false),
                new KeyboardInfo(), new EditorData(Colors.Red, Colors.White)));
        }

        BrushEngine engine = new();
        engine.ExecuteBrush(image, data, points, 0, ColorSpace.CreateSrgb(), SamplingOptions.Default);
        image.CommitChanges();

        return (engine, engine.StampCount);
    }

    private static (NodeGraph Graph, BrushOutputNode Brush) Graph(float width, float spacing)
    {
        NodeGraph graph = new();
        BrushOutputNode brush = new();
        graph.AddNode(brush);
        graph.CustomOutputNode = brush;
        brush.VectorShape.NonOverridenValue =
            new RectangleVectorData(new VecD(0, 0), new VecD(width, width))
            {
                Fill = true, FillPaintable = new ColorPaintable(Colors.Red)
            };
        brush.Fill.NonOverridenValue = new ColorPaintable(Colors.Red);
        brush.Spacing.NonOverridenValue = spacing;
        return (graph, brush);
    }

    private sealed class CountingShape(VecD center, VecD size) : RectangleVectorData(center, size)
    {
        public int Hashes { get; private set; }

        protected override int GetSpecificHash()
        {
            Hashes++;
            return base.GetSpecificHash();
        }
    }

    [NodeInfo("TestCounting")]
    private sealed class CountingNode : RenderNode
    {
        public InputProperty<Texture?> Input { get; }
        public int Runs { get; private set; }
        public int RunsWithoutASample { get; private set; }

        public CountingNode() => Input = CreateInput<Texture?>("Input", "INPUT", null);

        protected override void OnExecute(RenderContext context)
        {
            Runs++;
            RunsWithoutASample += Input.Value == null ? 1 : 0;
            base.OnExecute(context);
        }

        protected override void OnPaint(RenderContext context, Canvas surface) =>
            surface.DrawSurface(Input.Value!.DrawingSurface, 0, 0);

        public override Node CreateCopy() => new CountingNode();
    }
}
