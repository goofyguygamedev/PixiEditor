namespace PixiEditor.Models.Tools;

/// <summary>What a tool needs of a document to switch its overlay events off and on again.</summary>
internal interface IOverlaySuppressible
{
    void SuppressAllOverlayEvents(string suppressor);
    void RestoreAllOverlayEvents(string suppressor);
}

/// <summary>
/// Remembers which document a tool suppressed overlay events on, so the suppression is lifted
/// from that document rather than from whichever one happens to be active later.
/// </summary>
/// <remarks>
/// The fault this guards. A tool used to add its suppressor to the active document when it was
/// selected and remove it from the active document when it was deselected - two separate reads of
/// a property that changes. Alt switches to the colour picker transiently, so changing tab or
/// closing the document between the press and the release removed the suppressor from the wrong
/// document, or skipped the removal because no document was active. The first document was then
/// left suppressed for good, and a suppressed document gives its overlays no pointer events at
/// all: the brush shape overlay stops being told where the pointer is, so the brush and eraser
/// lose their ghost outline for the rest of the session.
/// </remarks>
internal sealed class OverlaySuppression
{
    private IOverlaySuppressible? held;
    private string? suppressor;

    /// <summary>The document currently suppressed, if any.</summary>
    internal IOverlaySuppressible? Held => held;

    /// <summary>
    /// Suppresses <paramref name="document"/>, lifting any suppression this instance still holds
    /// on another one first. A null document only lifts.
    /// </summary>
    public void SuppressOn(IOverlaySuppressible? document, string suppressor)
    {
        if (ReferenceEquals(held, document) && this.suppressor == suppressor)
            return;

        Restore();

        if (document is null)
            return;

        held = document;
        this.suppressor = suppressor;
        document.SuppressAllOverlayEvents(suppressor);
    }

    /// <summary>Lifts the suppression this instance holds. Doing it twice is harmless.</summary>
    public void Restore()
    {
        if (held is null || suppressor is null)
        {
            held = null;
            suppressor = null;
            return;
        }

        held.RestoreAllOverlayEvents(suppressor);
        held = null;
        suppressor = null;
    }
}
