namespace PixiEditor.ChangeableDocument.Helpers;

/// <summary>
/// Decides whether a layer may redraw only the chunks a change touched, or has to redraw its whole
/// region even though nothing outside those chunks moved.
/// </summary>
/// <remarks>
/// The viewport renders iteratively: it clips to the chunks a change touched, clears them and runs
/// the whole graph again, so every layer redraws itself inside that clip. Each layer is asked for
/// only the touched chunks, which is the point - it is what makes a brush stroke cheap on a
/// document with many layers.
/// </remarks>
public static class PartialLayerDraw
{
    /// <summary>
    /// Whether drawing only the touched chunks gives the same picture as drawing the whole region.
    /// </summary>
    /// <param name="iterativeRender">Whether this is a partial render at all.</param>
    /// <param name="hasAffectedChunks">Whether the render names the chunks it touched.</param>
    /// <param name="drawingThroughFilters">Whether the layer's filters are being applied to this draw.</param>
    /// <param name="hasImageFilter">Whether those filters include an image filter.</param>
    public static bool AffectedChunksAreEnough(
        bool iterativeRender, bool hasAffectedChunks, bool drawingThroughFilters, bool hasImageFilter)
    {
        if (!iterativeRender || !hasAffectedChunks)
        {
            return false;
        }

        // The fault this guards: a colour filter decides each pixel from that pixel alone, so it
        // does not care how much of the layer it is handed - but an image filter reads the pixels
        // *around* the one it writes. Handed only the touched chunks, a blur (and so a glow or a
        // shadow, which are blurs) builds its light out of artwork that stops dead at the chunk
        // edge: the layer's own glow changed shape under the brush while a layer above it was being
        // painted on, and the two layers' pixels looked like they had been merged. Drawing the
        // whole region costs a full-region composite, but the scene's clip still keeps the result
        // inside the touched chunks, so nothing outside them is repainted.
        return !(drawingThroughFilters && hasImageFilter);
    }
}
