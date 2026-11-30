using PixiEditor.ChangeableDocument.Changeables.Graph.Interfaces;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.FilterNodes;

namespace PixiEditor.ChangeableDocument.Helpers;

/// <summary>
/// Copies the adjustments hanging off a layer's Filters input onto a copy of that layer.
/// </summary>
/// <remarks>
/// A merge does not combine layers in place: it renders the members it is given through a graph
/// built of copies of them, and draws the result into a new layer. The copies were made with
/// <see cref="Changeables.Graph.Nodes.Node.Clone"/>, which copies a node's own input *values* but
/// cannot copy an input fed by a connection - and a layer's adjustments are fed by a connection.
/// So every filter was left behind, and merging a glowing layer gave pixels with no glow in them.
/// </remarks>
public static class LayerFilterChain
{
    /// <summary>
    /// Rebuilds <paramref name="source"/>'s filter chain onto <paramref name="target"/>, handing
    /// each new node to <paramref name="addToGraph"/> in the order it is created.
    /// </summary>
    /// <returns>How many filters were copied.</returns>
    public static int CopyOnto(StructureNode source, StructureNode target, Action<Node> addToGraph)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(addToGraph);

        // The chain runs outwards: the node connected to Filters is the last filter applied, and
        // its own Input is fed by the one before it. Copying from that end keeps that order, which
        // matters because filters do not commute - a blur then a tint is not a tint then a blur.
        IInputProperty nextInput = target.Filters;
        IOutputProperty? connection = source.Filters.Connection;
        int copied = 0;

        while (connection?.Node is FilterNode filter)
        {
            FilterNode copy = (FilterNode)filter.Clone();
            addToGraph(copy);
            copy.Output.ConnectTo(nextInput);

            nextInput = copy.Input;
            connection = filter.Input.Connection;
            copied++;
        }

        return copied;
    }
}
