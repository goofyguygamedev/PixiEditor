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
}
