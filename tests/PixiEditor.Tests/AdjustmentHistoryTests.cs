using PixiEditor.Helpers;

namespace PixiEditor.Tests;

/// <summary>
/// Covers stepping back through a live tool's adjustments, which is what makes Ctrl+Z walk back
/// through colour and tolerance changes instead of discarding the fill in one go.
/// </summary>
public class AdjustmentHistoryTests
{
    [Fact]
    public void WithOnlyTheOpeningStateThereIsNothingToStepBackTo()
    {
        AdjustmentHistory<int> history = new();
        history.Record(1);

        Assert.False(history.CanStepBack);
        Assert.False(history.TryStepBack(out _));
    }

    [Fact]
    public void AnAdjustmentCanBeTakenBack()
    {
        AdjustmentHistory<int> history = new();
        history.Record(1);
        history.Record(2);

        Assert.True(history.TryStepBack(out int previous));
        Assert.Equal(1, previous);
    }

    [Fact]
    public void AdjustmentsAreTakenBackOneAtATimeInOrder()
    {
        AdjustmentHistory<string> history = new();
        history.Record("fill");
        history.Record("red");
        history.Record("tolerance");

        Assert.True(history.TryStepBack(out string state));
        Assert.Equal("red", state);

        Assert.True(history.TryStepBack(out state));
        Assert.Equal("fill", state);

        // Back at the opening state: the next undo is for the caller to handle by dropping it all.
        Assert.False(history.TryStepBack(out _));
    }

    [Fact]
    public void AnEmptyHistoryIsSafeToStepBack()
    {
        AdjustmentHistory<int> history = new();

        Assert.False(history.CanStepBack);
        Assert.False(history.TryStepBack(out _));
        Assert.Equal(0, history.Count);
    }

    [Fact]
    public void RepeatingTheSameStateIsNotAnAdjustment()
    {
        // The fault this guards: a fill re-sends the same settings at every pixel the pointer
        // crosses. Recorded, each one became an undo step that appeared to do nothing while
        // re-filling, and the artist's real changes were buried under them.
        AdjustmentHistory<int> history = new();

        history.RecordIfChanged(1);

        for (int i = 0; i < 20; i++)
        {
            history.RecordIfChanged(1);
        }

        Assert.Equal(1, history.Count);
        Assert.False(history.CanStepBack);
    }

    [Fact]
    public void AChangedStateIsRecorded()
    {
        AdjustmentHistory<int> history = new();
        history.RecordIfChanged(1);
        history.RecordIfChanged(2);

        Assert.Equal(2, history.Count);
        Assert.True(history.TryStepBack(out int previous));
        Assert.Equal(1, previous);
    }

    [Fact]
    public void ReturningToAnEarlierValueCountsAsAChange()
    {
        // Setting a value back by hand is still something the artist did, and has to be its own
        // step; only an unchanged repeat is ignored.
        AdjustmentHistory<int> history = new();
        history.RecordIfChanged(1);
        history.RecordIfChanged(2);
        history.RecordIfChanged(1);

        Assert.Equal(3, history.Count);
    }

    [Fact]
    public void RecordingAfterSteppingBackContinuesFromThere()
    {
        AdjustmentHistory<int> history = new();
        history.Record(1);
        history.Record(2);
        history.TryStepBack(out _);
        history.Record(3);

        Assert.Equal(2, history.Count);
        Assert.True(history.TryStepBack(out int previous));
        Assert.Equal(1, previous);
    }
}
