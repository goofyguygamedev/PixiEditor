using PixiEditor.ChangeableDocument.Rendering;
using Drawie.Backend.Core.Surfaces.PaintImpl;
using PixiEditor.ChangeableDocument.Changeables.Graph.Interfaces;

namespace PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.FilterNodes;

public abstract class FilterNode : Node, IIterativeRenderSupport
{
    public const string OutputPropertyName = "Output";
    public const string InputPropertyName = "Input";

    public OutputProperty<Filter> Output { get; }

    public InputProperty<Filter?> Input { get; }

    protected override bool ExecuteOnlyOnCacheChange => true;
    protected override CacheTriggerFlags CacheTrigger => CacheTriggerFlags.Inputs;

    /// <summary>
    /// Whether the viewport may redraw only the chunks a change touched while this filter is in the
    /// graph.
    /// </summary>
    /// <remarks>
    /// A colour filter decides each pixel from that pixel alone, so it survives a partial render:
    /// true is right for it. A filter that reads the pixels *around* the one it writes does not,
    /// and must say so by overriding this. The fault it guards against: a partial render clips the
    /// scene to the touched chunks, so light a blur throws outside them is never drawn and light it
    /// threw there on an earlier frame is never cleared. A glowing layer's halo was left standing
    /// over a layer above it, as though the two had swapped places, and leftovers of an undone
    /// merge stayed on screen.
    /// </remarks>
    public virtual bool SupportsIterativeRendering => true;

    public FilterNode()
    {
        Output = CreateOutput<Filter>(OutputPropertyName, "FILTERS", null);
        Input = CreateInput<Filter>(InputPropertyName, "PREVIOUS", null);
    }

    protected override void OnExecute(RenderContext context)
    {
        var colorFilter = GetColorFilter(context);
        var imageFilter = GetImageFilter(context);

        if (colorFilter == null && imageFilter == null)
        {
            Output.Value = Input.Value;
            return;
        }

        var filter = Input.Value;

        Output.Value = filter == null ? new Filter(colorFilter, imageFilter) : filter.Add(colorFilter, imageFilter);
    }

    protected virtual ColorFilter? GetColorFilter(RenderContext context) => null;

    protected virtual ImageFilter? GetImageFilter(RenderContext context) => null;
}
