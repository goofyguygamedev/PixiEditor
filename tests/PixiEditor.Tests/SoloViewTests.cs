using PixiEditor.Models.Handlers;
using PixiEditor.Models.Layers;

namespace PixiEditor.Tests;

/// <summary>
/// Covers the two rules behind solo view: what it hides, and what it puts back afterwards.
/// </summary>
public class SoloViewTests
{
    [Fact]
    public void TheSoloedLayerStaysVisible()
    {
        Assert.True(SoloView.ShouldBeVisibleUnderSolo(isFolder: false, isKeptVisible: true));
    }

    [Fact]
    public void OtherLayersAreHidden()
    {
        Assert.False(SoloView.ShouldBeVisibleUnderSolo(isFolder: false, isKeptVisible: false));
    }

    [Fact]
    public void FoldersAreNeverHidden()
    {
        // The fault this guards: a hidden folder suppresses its layers whatever their own eyes
        // say, so unhiding a layer by hand while soloing changed nothing on the canvas. A folder
        // with every layer hidden draws nothing regardless.
        Assert.True(SoloView.ShouldBeVisibleUnderSolo(isFolder: true, isKeptVisible: false));
        Assert.True(SoloView.ShouldBeVisibleUnderSolo(isFolder: true, isKeptVisible: true));
    }

    [Fact]
    public void AMemberStillAsSoloLeftItIsPutBack()
    {
        Assert.True(SoloView.ShouldRestore(currentVisibility: false, setBySolo: false));
        Assert.True(SoloView.ShouldRestore(currentVisibility: true, setBySolo: true));
    }

    [Fact]
    public void AMemberChangedByHandIsLeftAlone()
    {
        // Unhidden while soloing: switching solo off must not take that back.
        Assert.False(SoloView.ShouldRestore(currentVisibility: true, setBySolo: false));

        // And hidden by hand while soloing, which solo had made visible.
        Assert.False(SoloView.ShouldRestore(currentVisibility: false, setBySolo: true));
    }
    private static readonly Guid Soloed = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Other = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Gone = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public void SwitchingOffPutsBackWhatSoloHid()
    {
        Dictionary<Guid, (bool, bool)> touched = new()
        {
            [Soloed] = (true, true), [Other] = (true, false)
        };
        Dictionary<Guid, bool> state = new() { [Soloed] = true, [Other] = false };

        Dictionary<Guid, bool> writes = SoloView.PlanRestore(touched, state);

        Assert.True(Assert.Contains(Other, (IDictionary<Guid, bool>)writes));
        Assert.DoesNotContain(Soloed, writes.Keys);
    }

    [Fact]
    public void AMemberAlreadyRightIsNotWritten()
    {
        // One write per member is one undo entry and one render, so the ones already correct are
        // left out rather than set to the value they hold.
        Dictionary<Guid, (bool, bool)> touched = new() { [Other] = (false, false) };
        Dictionary<Guid, bool> state = new() { [Other] = false };

        Assert.Empty(SoloView.PlanRestore(touched, state));
    }

    [Fact]
    public void AMemberNoLongerInTheDocumentIsSkipped()
    {
        Dictionary<Guid, (bool, bool)> touched = new() { [Gone] = (true, false) };

        Assert.Empty(SoloView.PlanRestore(touched, new Dictionary<Guid, bool>()));
    }

    [Fact]
    public void AHandChangeWhileSoloingSurvivesSwitchingOff()
    {
        // Solo hid it and the artist turned it back on. Putting it back to hidden would undo their
        // own decision.
        Dictionary<Guid, (bool, bool)> touched = new() { [Other] = (false, false) };
        Dictionary<Guid, bool> state = new() { [Other] = true };

        Assert.Empty(SoloView.PlanRestore(touched, state));
    }

    /// <summary>
    /// Switching solo off mid-change must leave the record alone. The writes are dropped in
    /// silence in that case, and clearing what was visible against them is what hid layers for
    /// good; the rule both solo and the show-all button ask is <see cref="HiddenLayers"/>'s.
    /// </summary>
    [Fact]
    public void SwitchingOffMidChangeIsRefusedRatherThanLosingTheRecord()
    {
        Assert.False(HiddenLayers.CanWriteVisibility(blockingChangeActive: true));

        // Both entry points say so to their caller rather than appearing to have worked, so a
        // future caller can tell a refusal from a toggle that did something.
        Assert.Equal(typeof(bool), typeof(SoloView).GetMethod(nameof(SoloView.Toggle))!.ReturnType);
        Assert.Equal(typeof(bool),
            typeof(SoloView).GetMethod(nameof(SoloView.Restore), [typeof(IDocument)])!.ReturnType);
    }

    /// <summary>
    /// The fault this guards. Soloing a second layer restores the first one's work and then saves
    /// what is visible as the artist's own. Both happen in one change block, so nothing has been
    /// applied and asking the document returns the first solo's hidden layers - which were then
    /// saved as the artist's own, and switching off restored a near-blank canvas.
    /// </summary>
    [Fact]
    public void RestoringFeedsTheNextSoloTheArtistsOwnVisibility()
    {
        Dictionary<Guid, (bool, bool)> touched = new()
        {
            [Soloed] = (true, true), [Other] = (true, false)
        };

        // What the document reports during the click: the first solo's doing.
        Dictionary<Guid, bool> state = new() { [Soloed] = true, [Other] = false };

        foreach ((Guid id, bool value) in SoloView.PlanRestore(touched, state))
        {
            state[id] = value;
        }

        // Carried forward, so a solo starting from here saves both as visible, not Other as hidden.
        Assert.True(state[Soloed]);
        Assert.True(state[Other]);
    }
}
