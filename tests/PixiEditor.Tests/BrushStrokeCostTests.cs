using Avalonia.Headless.XUnit;
using ChunkyImageLib;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Backend.Core.ColorsImpl.Paintables;
using Drawie.Backend.Core.Surfaces;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument.Changeables.Brushes;
using PixiEditor.ChangeableDocument.Changeables.Graph;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.Brushes;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.Shapes.Data;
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
        using ChunkyImage image = new(new VecI(Side, Side));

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
}
