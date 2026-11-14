using PixiEditor.Models.Handlers;

namespace PixiEditor.Models.Layers;

/// <summary>
/// Shows one layer on its own and remembers what was visible beforehand, so switching it off puts
/// the document back the way the artist left it. One of these belongs to each document.
/// </summary>
internal class SoloView
{
    private Guid? soloed;

    /// <summary>
    /// Per member: what it was before solo, and what solo set it to. The second is how a change
    /// made by hand while soloing is spotted later, without watching every member for events.
    /// </summary>
    private readonly Dictionary<Guid, (bool Before, bool SetBySolo)> touched = new();

    public bool IsSoloing(Guid member) => soloed == member;

    /// <summary>
    /// Whether solo should leave this member visible.
    /// </summary>
    /// <remarks>
    /// Folders are left alone. A hidden folder suppresses everything inside it however its own
    /// layers are set, so hiding folders meant that unhiding a layer by hand while soloing turned
    /// its eye on and changed nothing on the canvas. A folder whose layers are all hidden draws
    /// nothing anyway, so there is nothing to gain by hiding it as well.
    /// </remarks>
    internal static bool ShouldBeVisibleUnderSolo(bool isFolder, bool isKeptVisible) =>
        isFolder || isKeptVisible;

    /// <summary>
    /// Whether switching solo off should put this member back to how it was.
    /// </summary>
    /// <remarks>
    /// Only if it is still as solo left it. Where it is not, the artist set it themselves while
    /// soloing, and that is a decision to keep rather than quietly undo.
    /// </remarks>
    internal static bool ShouldRestore(bool currentVisibility, bool setBySolo) =>
        currentVisibility == setBySolo;

    /// <summary>
    /// Solos the member, or puts everything back if it is already the one being soloed. Soloing a
    /// second layer restores first, so the saved visibility is always the artist's own and never a
    /// previous solo's handiwork.
    /// </summary>
    public void Toggle(IDocument document, Guid member)
    {
        bool wasAlreadySoloed = soloed == member;

        Restore(document);

        if (!wasAlreadySoloed)
        {
            Show(document, member);
        }
    }

    public void Restore(IDocument document)
    {
        foreach ((Guid id, (bool before, bool setBySolo)) in touched)
        {
            IStructureMemberHandler? member = document.StructureHelper.Find(id);

            if (member is null || !ShouldRestore(member.IsVisibleBindable, setBySolo))
            {
                continue;
            }

            if (member.IsVisibleBindable != before)
            {
                member.IsVisibleBindable = before;
            }
        }

        touched.Clear();
        soloed = null;
    }

    private void Show(IDocument document, Guid member)
    {
        // The folders a layer sits in have to stay visible too, or soloing something nested just
        // hides everything.
        HashSet<Guid> keepVisible = [member];
        foreach (IStructureMemberHandler parent in document.StructureHelper.GetParents(member))
        {
            keepVisible.Add(parent.Id);
        }

        foreach (IStructureMemberHandler other in document.StructureHelper.GetAllMembers())
        {
            bool shouldBeVisible =
                ShouldBeVisibleUnderSolo(other is IFolderHandler, keepVisible.Contains(other.Id));

            touched[other.Id] = (other.IsVisibleBindable, shouldBeVisible);

            if (other.IsVisibleBindable != shouldBeVisible)
            {
                other.IsVisibleBindable = shouldBeVisible;
            }
        }

        soloed = member;
    }
}
