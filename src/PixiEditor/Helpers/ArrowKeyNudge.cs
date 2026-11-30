namespace PixiEditor.Helpers;

/// <summary>
/// Who the arrow keys belong to: the object being moved, or the animation frame.
/// </summary>
/// <remarks>
/// Both are bound to the same keys, so the two have to agree. The nudge acts when this says so and
/// the frame step stands down, rather than each deciding for itself and an arrow doing both.
/// </remarks>
internal static class ArrowKeyNudge
{
    /// <summary>
    /// Whether an arrow key should move the selected object.
    /// </summary>
    /// <param name="transformActive">A transform, line or path is live on the canvas.</param>
    /// <param name="moveToolActive">The move tool is the tool in hand.</param>
    /// <param name="hasSelectedMember">There is a layer or folder chosen to move.</param>
    /// <remarks>
    /// A live transform is the plain case. The move tool with something chosen is the other one:
    /// it drops its box whenever the chosen layers change, and only a click on the canvas brought
    /// it back, so the arrow keys were dead until the mouse had been used. Moving without the
    /// mouse is the whole point of them, so the box is started on demand instead.
    /// </remarks>
    public static bool ShouldMoveObject(bool transformActive, bool moveToolActive, bool hasSelectedMember) =>
        transformActive || (moveToolActive && hasSelectedMember);
}
