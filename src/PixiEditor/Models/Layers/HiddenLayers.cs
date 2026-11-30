namespace PixiEditor.Models.Layers;

/// <summary>
/// When to offer the artist a way out of a document where most layers are switched off.
/// </summary>
/// <remarks>
/// Solo view restores visibility through <see cref="SoloView"/>, but those writes are discarded
/// whenever a blocking change is active - the setter behind them does nothing in that case and
/// says so to no one. Solo now declines to write, and to forget what it was holding, while that is
/// true, so the layers are no longer stranded. This stays as the plain way out for a document that
/// has ended up mostly switched off, whatever put it that way.
/// </remarks>
internal static class HiddenLayers
{
    /// <summary>
    /// How many hidden members it takes before the way out is worth showing. Hiding one or two
    /// layers is ordinary work and the offer would just be in the way; past that it starts to look
    /// like something went wrong.
    /// </summary>
    public const int OfferThreshold = 3;

    public static bool ShouldOfferShowAll(int hiddenCount) => hiddenCount > OfferThreshold;

    /// <summary>
    /// Whether a visibility write would reach the document at all.
    /// </summary>
    /// <remarks>
    /// The fault behind all of this. While a blocking change is in progress - a transform waiting
    /// to be confirmed, an image pasted and not yet placed - StructureMemberViewModel's visibility
    /// setter discards what it is given and returns as though it had worked. Anything that keeps
    /// its own record of what it changed has to ask first, or it clears that record against writes
    /// which never happened. Refusing outright is what every operation in DocumentOperationsModule
    /// already does mid-change, and it leaves the artist's next click, once the change is
    /// committed, working normally.
    /// </remarks>
    public static bool CanWriteVisibility(bool blockingChangeActive) => !blockingChangeActive;
}
