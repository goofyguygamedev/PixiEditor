using PixiEditor.Models.Layers;
using Xunit;

namespace PixiEditor.Tests;

public class HiddenLayersTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void OrdinaryHidingDoesNotRaiseTheOffer(int hidden)
    {
        // Switching a few layers off is normal work, not a document that needs rescuing.
        Assert.False(HiddenLayers.ShouldOfferShowAll(hidden));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(12)]
    public void MoreThanThreeHiddenRaisesTheOffer(int hidden)
    {
        Assert.True(HiddenLayers.ShouldOfferShowAll(hidden));
    }

    [Fact]
    public void TheThresholdIsTheLastCountThatStaysQuiet()
    {
        Assert.False(HiddenLayers.ShouldOfferShowAll(HiddenLayers.OfferThreshold));
        Assert.True(HiddenLayers.ShouldOfferShowAll(HiddenLayers.OfferThreshold + 1));
    }

    [Fact]
    public void VisibilityIsNotWrittenMidChange()
    {
        // The fault behind the stranded layers. The setter discards visibility writes while a
        // blocking change is active and reports nothing, so solo cleared its record of what was
        // visible against writes that never happened - and the layers it hid had nothing left
        // that knew they were ever on. Solo and the show-all button both ask this first.
        Assert.False(HiddenLayers.CanWriteVisibility(blockingChangeActive: true));
    }

    [Fact]
    public void VisibilityIsWrittenWhenNothingIsInProgress()
    {
        // And the refusal is only for mid-change: an ordinary click must still work.
        Assert.True(HiddenLayers.CanWriteVisibility(blockingChangeActive: false));
    }
}
