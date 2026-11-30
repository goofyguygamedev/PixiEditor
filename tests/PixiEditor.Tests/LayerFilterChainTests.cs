using Drawie.Backend.Core.ColorsImpl;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.Effects;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.FilterNodes;
using PixiEditor.ChangeableDocument.Helpers;

namespace PixiEditor.Tests;

/// <summary>
/// Covers carrying a layer's adjustments over to the copy of it that a merge renders through.
/// Without this a merge quietly threw every adjustment away.
/// </summary>
public class LayerFilterChainTests : PixiEditorTest
{
    private const int Side = 16;

    private static ImageLayerNode Layer() => new(new VecI(Side), ColorSpace.CreateSrgb());

    [Fact]
    public void ALayerWithNoAdjustmentsCopiesNothing()
    {
        ImageLayerNode source = Layer();
        ImageLayerNode target = Layer();
        List<Node> added = new();

        Assert.Equal(0, LayerFilterChain.CopyOnto(source, target, added.Add));

        Assert.Empty(added);
        Assert.Null(target.Filters.Connection);
    }

    [Fact]
    public void AGlowIsCopiedWithItsSettings()
    {
        // The fault this guards: Node.Clone copies a node's own input values but cannot copy an
        // input that a connection feeds, and a layer's adjustments arrive by connection - so the
        // merged pixels came out with no glow in them at all.
        ImageLayerNode source = Layer();
        GlowNode glow = new();
        glow.Radius.NonOverridenValue = new VecD(7, 7);
        glow.Brightness.NonOverridenValue = 2.5;
        glow.Color.NonOverridenValue = Colors.Red;
        glow.Output.ConnectTo(source.Filters);

        ImageLayerNode target = Layer();
        List<Node> added = new();

        Assert.Equal(1, LayerFilterChain.CopyOnto(source, target, added.Add));

        GlowNode copy = Assert.IsType<GlowNode>(Assert.Single(added));
        Assert.NotSame(glow, copy);
        Assert.Equal(new VecD(7, 7), copy.Radius.Value);
        Assert.Equal(2.5, copy.Brightness.Value);
        Assert.Equal(Colors.Red, copy.Color.Value);
        Assert.Same(copy.Output, target.Filters.Connection);
    }

    [Fact]
    public void TheOriginalLayerKeepsItsOwnAdjustment()
    {
        // Copying must not move the filter: the layers being merged are still in the document
        // until the merge's own delete runs, and an undo puts them back expecting their
        // adjustments intact.
        ImageLayerNode source = Layer();
        GlowNode glow = new();
        glow.Output.ConnectTo(source.Filters);

        LayerFilterChain.CopyOnto(source, Layer(), _ => { });

        Assert.Same(glow.Output, source.Filters.Connection);
    }

    [Fact]
    public void AChainOfAdjustmentsKeepsItsOrder()
    {
        // Filters do not commute - a blur then a tint is not a tint then a blur - so the copy has
        // to come out in the same order the artist stacked them.
        ImageLayerNode source = Layer();
        BlurNode blur = new();
        GlowNode glow = new();
        blur.Output.ConnectTo(glow.Input);
        glow.Output.ConnectTo(source.Filters);

        ImageLayerNode target = Layer();
        List<Node> added = new();

        Assert.Equal(2, LayerFilterChain.CopyOnto(source, target, added.Add));

        GlowNode glowCopy = Assert.IsType<GlowNode>(added[0]);
        BlurNode blurCopy = Assert.IsType<BlurNode>(added[1]);
        Assert.Same(glowCopy.Output, target.Filters.Connection);
        Assert.Same(blurCopy.Output, glowCopy.Input.Connection);
        Assert.Null(blurCopy.Input.Connection);
    }
}
