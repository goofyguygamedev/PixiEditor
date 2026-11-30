using PixiEditor.Models.Handlers;

namespace PixiEditor.Models.Layers;

/// <summary>
/// Shows one layer on its own and remembers what was visible beforehand, so switching it off puts
/// the document back the way the artist left it. One of these belongs to each document.
/// </summary>
/// <remarks>
/// Visibility is read from the document once per click, before anything is written, and tracked in
/// here from then on. A write goes through the action accumulator, and the whole toggle runs inside
/// a change block, so nothing is applied until the click is over - reading a member back in the
/// middle returns what it was before the click, not what has just been asked of it.
/// </remarks>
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
    /// What switching solo off should write, given where every member stands now.
    /// </summary>
    /// <param name="state">
    /// Visibility as it stands, which is not what the document reports mid-click. Soloing a second
    /// layer restores the first one's work and then saves what is visible as the artist's own, and
    /// taking that from the document returned the previous solo's hidden layers - so switching off
    /// put the document back to a near-blank canvas instead of the artist's own layers.
    /// </param>
    /// <returns>The members to write, and what to write to them. Members already right are absent.</returns>
    internal static Dictionary<Guid, bool> PlanRestore(
        IReadOnlyDictionary<Guid, (bool Before, bool SetBySolo)> touched,
        IReadOnlyDictionary<Guid, bool> state)
    {
        Dictionary<Guid, bool> writes = new();

        foreach ((Guid id, (bool before, bool setBySolo)) in touched)
        {
            // Absent from the state means the member is gone from the document.
            if (!state.TryGetValue(id, out bool current))
            {
                continue;
            }

            if (!ShouldRestore(current, setBySolo) || current == before)
            {
                continue;
            }

            writes[id] = before;
        }

        return writes;
    }

    /// <summary>
    /// Solos the member, or puts everything back if it is already the one being soloed. Soloing a
    /// second layer restores first, so the saved visibility is always the artist's own and never a
    /// previous solo's handiwork.
    /// </summary>
    /// <returns>
    /// False if a blocking change is in progress, in which case nothing was written and nothing
    /// was forgotten - the same click works once the change is committed.
    /// </returns>
    public bool Toggle(IDocument document, Guid member)
    {
        if (!HiddenLayers.CanWriteVisibility(document.BlockingUpdateableChangeActive))
        {
            return false;
        }

        Dictionary<Guid, bool> state = ReadVisibility(document);
        bool wasAlreadySoloed = soloed == member;

        Restore(document, state);

        if (!wasAlreadySoloed)
        {
            Show(document, member, state);
        }

        return true;
    }

    /// <returns>False if a blocking change is in progress; see <see cref="Toggle"/>.</returns>
    public bool Restore(IDocument document)
    {
        if (!HiddenLayers.CanWriteVisibility(document.BlockingUpdateableChangeActive))
        {
            return false;
        }

        Restore(document, ReadVisibility(document));
        return true;
    }

    private static Dictionary<Guid, bool> ReadVisibility(IDocument document) =>
        document.StructureHelper.GetAllMembers().ToDictionary(x => x.Id, x => x.IsVisibleBindable);

    /// <param name="state">
    /// Updated with what this writes, so anything following in the same click builds on it rather
    /// than on the document, which cannot see these writes yet.
    /// </param>
    /// <remarks>
    /// Clears the record at the end, so only the callers that have established the writes can land
    /// may call it. Clearing it against dropped writes is what left layers hidden for good.
    /// </remarks>
    private void Restore(IDocument document, Dictionary<Guid, bool> state)
    {
        foreach ((Guid id, bool value) in PlanRestore(touched, state))
        {
            IStructureMemberHandler? member = document.StructureHelper.Find(id);

            if (member is null)
            {
                continue;
            }

            member.IsVisibleBindable = value;
            state[id] = value;
        }

        touched.Clear();
        soloed = null;
    }

    private void Show(IDocument document, Guid member, Dictionary<Guid, bool> state)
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

            bool current = state.TryGetValue(other.Id, out bool known) ? known : other.IsVisibleBindable;

            touched[other.Id] = (current, shouldBeVisible);

            if (current != shouldBeVisible)
            {
                other.IsVisibleBindable = shouldBeVisible;
                state[other.Id] = shouldBeVisible;
            }
        }

        soloed = member;
    }
}
