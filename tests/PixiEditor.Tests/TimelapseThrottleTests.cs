using PixiEditor.Models.Timelapse;
using Xunit;

namespace PixiEditor.Tests;

public class TimelapseThrottleTests
{
    [Fact]
    public void EveryActionIsCapturedByDefault()
    {
        Assert.True(TimelapseThrottle.ShouldCapture(1, TimelapseThrottle.MinEveryNth));
    }

    [Fact]
    public void SkipsUntilTheNthActionArrives()
    {
        Assert.False(TimelapseThrottle.ShouldCapture(1, 3));
        Assert.False(TimelapseThrottle.ShouldCapture(2, 3));
        Assert.True(TimelapseThrottle.ShouldCapture(3, 3));
    }

    [Fact]
    public void AnActionBeyondTheNthStillCaptures()
    {
        // A frame the recorder could not take at the time must not leave the count stranded
        // above the threshold with capture switched off forever.
        Assert.True(TimelapseThrottle.ShouldCapture(7, 3));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void AMeaninglessSettingFallsBackToEveryAction(int everyNth)
    {
        Assert.Equal(TimelapseThrottle.MinEveryNth, TimelapseThrottle.Clamp(everyNth));
        Assert.True(TimelapseThrottle.ShouldCapture(1, everyNth));
    }

    [Fact]
    public void AnAbsurdSettingIsCappedRatherThanObeyed()
    {
        Assert.Equal(TimelapseThrottle.MaxEveryNth, TimelapseThrottle.Clamp(10_000));
        Assert.True(TimelapseThrottle.ShouldCapture(TimelapseThrottle.MaxEveryNth, 10_000));
    }

    [Fact]
    public void TheSettingsPageAgreesWithTheRecorderAboutTheBounds()
    {
        Assert.Equal(TimelapseThrottle.MinEveryNth, ViewModels.UserPreferences.Settings.TimelapseOptionsRange.MinEveryNth);
        Assert.Equal(TimelapseThrottle.MaxEveryNth, ViewModels.UserPreferences.Settings.TimelapseOptionsRange.MaxEveryNth);
    }
}
