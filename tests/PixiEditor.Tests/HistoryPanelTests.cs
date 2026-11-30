using PixiEditor.ChangeableDocument.Helpers;
using PixiEditor.Helpers;
using Xunit;

namespace PixiEditor.Tests;

public class HistoryPanelTests
{
    [Theory]
    [InlineData("DrawRasterLine_UpdateableChange", "Draw Raster Line")]
    [InlineData("FillArea_UpdateableChange", "Fill Area")]
    [InlineData("Undo", "Undo")]
    public void NamesAreSplitIntoWords(string typeName, string expected)
    {
        Assert.Equal(expected, HistoryLabel.Split(typeName));
    }

    [Fact]
    public void DescribingTheSameTypeTwiceGivesTheSameString()
    {
        // The panel asks after every stroke, so the answer is cached rather than rebuilt.
        Assert.Same(
            HistoryLabel.Describe(typeof(HistoryPanelTests)),
            HistoryLabel.Describe(typeof(HistoryPanelTests)));
    }

    [Fact]
    public void AFullHistoryOffersAStartToJumpBackTo()
    {
        List<HistoryRow> rows = HistoryRows.Build(new[] { "One", "Two" }, false, Array.Empty<string>());

        Assert.Equal("Start", rows[0].Label);
        Assert.Equal(-2, rows[0].Steps);
    }

    [Fact]
    public void ACutShortHistoryOffersNoStart()
    {
        // The oldest steps are not listed, so there is nothing for a Start row to return to.
        List<HistoryRow> rows = HistoryRows.Build(new[] { "One", "Two" }, true, Array.Empty<string>());

        Assert.DoesNotContain(rows, row => row.Label == "Start");
    }

    [Fact]
    public void TheNewestDoneStepIsTheCurrentOne()
    {
        List<HistoryRow> rows = HistoryRows.Build(new[] { "One", "Two" }, true, Array.Empty<string>());

        Assert.Equal("Two", rows[^1].Label);
        Assert.True(rows[^1].IsCurrent);
        Assert.Equal(0, rows[^1].Steps);
        Assert.False(rows[0].IsCurrent);
        Assert.Equal(-1, rows[0].Steps);
    }

    [Fact]
    public void UndoneStepsCountForwardsAndAreMarkedUndone()
    {
        List<HistoryRow> rows = HistoryRows.Build(new[] { "One" }, true, new[] { "Two", "Three" });

        Assert.Equal(new[] { 1, 2 }, rows.Where(row => row.IsUndone).Select(row => row.Steps));
        Assert.Equal(new[] { "Two", "Three" }, rows.Where(row => row.IsUndone).Select(row => row.Label));
    }

    [Fact]
    public void AnEmptyHistoryIsAtItsStart()
    {
        List<HistoryRow> rows = HistoryRows.Build(Array.Empty<string>(), false, Array.Empty<string>());

        HistoryRow only = Assert.Single(rows);
        Assert.Equal("Start", only.Label);
        Assert.True(only.IsCurrent);
        Assert.Equal(0, only.Steps);
    }
}
