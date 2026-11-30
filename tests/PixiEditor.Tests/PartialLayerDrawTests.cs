using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.Effects;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.FilterNodes;
using PixiEditor.ChangeableDocument.Helpers;

namespace PixiEditor.Tests;

/// <summary>
/// Covers which layers may be redrawn from only the chunks a change touched. Getting this wrong is
/// what made a glowing layer change under the brush while the layer above it was being painted on.
/// </summary>
public class PartialLayerDrawTests
{
    [Fact]
    public void APlainLayerIsRedrawnFromTheTouchedChunksAlone()
    {
        Assert.True(PartialLayerDraw.AffectedChunksAreEnough(
            iterativeRender: true, hasAffectedChunks: true, drawingThroughFilters: false,
            hasImageFilter: false));
    }

    [Fact]
    public void AColourFilterDoesNotNeedMoreThanTheTouchedChunks()
    {
        // A colour filter decides each pixel from that pixel alone, so the cheap path stays cheap
        // for sepia, invert and the rest of them.
        Assert.True(PartialLayerDraw.AffectedChunksAreEnough(
            iterativeRender: true, hasAffectedChunks: true, drawingThroughFilters: true,
            hasImageFilter: false));
    }

    [Fact]
    public void AnImageFilterNeedsTheWholeRegion()
    {
        // The fault this guards: a glow built from only the touched chunks stops at the chunk edge,
        // so painting on a layer above a glowing layer changed the glowing layer.
        Assert.False(PartialLayerDraw.AffectedChunksAreEnough(
            iterativeRender: true, hasAffectedChunks: true, drawingThroughFilters: true,
            hasImageFilter: true));
    }

    [Fact]
    public void AnImageFilterThatIsNotBeingAppliedCostsNothing()
    {
        // The filterless outputs (previews, clip sources) draw the layer without its filters, so
        // nothing downstream reads neighbouring pixels and the cheap path is still correct.
        Assert.True(PartialLayerDraw.AffectedChunksAreEnough(
            iterativeRender: true, hasAffectedChunks: true, drawingThroughFilters: false,
            hasImageFilter: true));
    }

    [Fact]
    public void AFullRenderNeverTakesThePartialPath()
    {
        Assert.False(PartialLayerDraw.AffectedChunksAreEnough(
            iterativeRender: false, hasAffectedChunks: true, drawingThroughFilters: false,
            hasImageFilter: false));
        Assert.False(PartialLayerDraw.AffectedChunksAreEnough(
            iterativeRender: true, hasAffectedChunks: false, drawingThroughFilters: false,
            hasImageFilter: false));
    }

    [Fact]
    public void TheFiltersThatReadNeighbouringPixelsAreTheOnesThatBuildAnImageFilter()
    {
        // Pins which filter nodes the rule above has to cover: a new filter node that blurs,
        // offsets or otherwise samples around a pixel does so by overriding GetImageFilter, and
        // this names every node that does today so adding one is a deliberate act.
        Type[] expected =
        [
            typeof(GlowNode), typeof(BlurNode), typeof(ShadowNode), typeof(KernelFilterNode)
        ];

        Assert.Equal(expected.OrderBy(t => t.Name), ImageFilterNodes().OrderBy(t => t.Name));
    }

    [Fact]
    public void EveryFilterThatReadsNeighboursKeepsTheViewportOffThePartialPath()
    {
        // The whole-region draw above is only half of it: a partial render also clips the scene to
        // the touched chunks, so light a blur throws outside them is never drawn and light it threw
        // there earlier is never cleared. A filter that reads neighbours has to turn the partial
        // render off for the document, which it does by reporting this.
        foreach (Type type in ImageFilterNodes())
        {
            FilterNode node = (FilterNode)Activator.CreateInstance(type)!;
            Assert.False(node.SupportsIterativeRendering, $"{type.Name} must opt out");
        }
    }

    [Fact]
    public void AColourFilterLeavesThePartialRenderAlone()
    {
        // Sepia and the rest decide each pixel from that pixel alone, so they must not cost the
        // document its partial rendering.
        Assert.True(new SepiaFilterNode().SupportsIterativeRendering);
        Assert.True(new InvertFilterNode().SupportsIterativeRendering);
    }

    private static Type[] ImageFilterNodes() =>
        typeof(FilterNode).Assembly
            .GetTypes()
            .Where(t => t.IsSubclassOf(typeof(FilterNode)) && !t.IsAbstract)
            .Where(t => t
                .GetMethod("GetImageFilter",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.DeclaringType != typeof(FilterNode))
            .ToArray();
}
