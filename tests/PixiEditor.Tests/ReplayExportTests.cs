using System.Text.Json;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using Drawie.Numerics;
using PixiEditor.Models.Timelapse;

namespace PixiEditor.Tests;

/// <summary>
/// Covers what the export window tells the artist before they commit to a render: how much of the
/// session goes in, how long the clip comes out, and how long the wait will be.
/// </summary>
public class ReplayExportTests
{
    private static readonly VecI Frame = new(256, 256);

    private static ReplayExportPlan Plan(int captured, double target = 30, double hold = 1,
        double measured = 0) =>
        ReplayExport.Plan(captured, target, hold, Frame, measured);

    [Fact]
    public void AShortSessionUsesEveryFrameItHas()
    {
        ReplayExportPlan plan = Plan(300);

        Assert.Equal(300, plan.UsedFrames);
        Assert.False(plan.FramesSkipped);
        Assert.Equal(TimelapseRecorder.OutputFps, plan.Fps);
    }

    [Fact]
    public void ALongSessionIsSampledDownToTheTargetLength()
    {
        // Thirty seconds at thirty frames a second is nine hundred frames, however many were taken.
        ReplayExportPlan plan = Plan(5000, target: 30, hold: 0);

        Assert.Equal(900, plan.UsedFrames);
        Assert.True(plan.FramesSkipped);
        Assert.Equal(30, plan.DurationSeconds, 1);
    }

    [Fact]
    public void TheClipNeverRunsPastTheFrameCeiling()
    {
        ReplayExportPlan plan = Plan(100_000, target: 0, hold: 0);

        Assert.Equal(TimelapseRecorder.MaxExportFrames, plan.UsedFrames);
    }

    [Fact]
    public void AHandfulOfFramesIsSlowedDownRatherThanBlinkingPast()
    {
        // A second's worth of frames would be gone before it could be watched, so the rate drops
        // until the clip lasts at least the minimum.
        ReplayExportPlan plan = Plan(30, hold: 0);

        Assert.True(plan.Fps < TimelapseRecorder.OutputFps, $"still {plan.Fps} fps");
        Assert.True(plan.DurationSeconds >= TimelapseRecorder.MinReplaySeconds,
            $"only {plan.DurationSeconds} seconds");
    }

    [Fact]
    public void TheHoldOnTheLastFrameIsPartOfTheLength()
    {
        ReplayExportPlan withoutHold = Plan(900, hold: 0);
        ReplayExportPlan withHold = Plan(900, hold: 2);

        Assert.Equal(0, withoutHold.HoldFrames);
        Assert.True(withHold.HoldFrames > 0);
        Assert.Equal(withoutHold.DurationSeconds + 2, withHold.DurationSeconds, 1);
    }

    [Fact]
    public void AnEmptySessionPlansNothingRatherThanDividingByZero()
    {
        ReplayExportPlan plan = Plan(0);

        Assert.Equal(0, plan.UsedFrames);
        Assert.Equal(0, plan.DurationSeconds);
        Assert.False(double.IsNaN(plan.DurationSeconds));
    }

    [Fact]
    public void TheEstimateGrowsWithTheWork()
    {
        ReplayExportPlan small = Plan(100, target: 10, hold: 0);
        ReplayExportPlan large = Plan(3000, target: 60, hold: 0);

        Assert.True(large.EstimatedRender > small.EstimatedRender);
        Assert.True(small.EstimatedRender > TimeSpan.Zero);
    }

    [Fact]
    public void TheEstimateSaysSoWhileItIsStillAGuess()
    {
        Assert.True(Plan(900, measured: 0).EstimateIsAGuess);
        Assert.False(Plan(900, measured: 20_000_000).EstimateIsAGuess);
    }

    [Fact]
    public void ASlowerMachineIsGivenALongerEstimate()
    {
        ReplayExportPlan quick = Plan(900, measured: 80_000_000);
        ReplayExportPlan slow = Plan(900, measured: 8_000_000);

        Assert.True(slow.EstimatedRender > quick.EstimatedRender);
    }

    [Fact]
    public void TheFirstRenderTeachesItHowFastThisMachineIs()
    {
        ReplayExportPlan plan = Plan(900, hold: 0);
        double learned = ReplayExport.LearnRate(0, plan, TimeSpan.FromSeconds(31));

        // 900 frames of 256x256, upscaled by four to reach the long edge, in thirty seconds of
        // work after the startup second.
        Assert.True(learned > 0);

        ReplayExportPlan next = ReplayExport.Plan(900, 30, 0, Frame, learned);
        Assert.False(next.EstimateIsAGuess);
        Assert.Equal(31, next.EstimatedRender.TotalSeconds, 1);
    }

    [Fact]
    public void OneOddRenderDoesNotThrowTheNextEstimateOut()
    {
        // Averaged with what was known, so a render that shared the machine with something heavy
        // moves the estimate rather than replacing it.
        ReplayExportPlan plan = Plan(900, hold: 0);

        double learned = ReplayExport.LearnRate(20_000_000, plan, TimeSpan.FromSeconds(600));

        Assert.True(learned < 20_000_000, "the slow render was ignored");
        Assert.True(learned > 10_000_000, "the slow render was taken at face value");
    }

    [Fact]
    public void ARenderThatTookNoTimeTeachesNothing()
    {
        ReplayExportPlan plan = Plan(900);

        Assert.Equal(5_000_000, ReplayExport.LearnRate(5_000_000, plan, TimeSpan.FromSeconds(0.2)));
    }

    [Theory]
    [InlineData(0.4, "<1s")]
    [InlineData(12, "12s")]
    [InlineData(95, "1m 35s")]
    public void TimesAreSpelledOutForReading(double seconds, string expected)
    {
        Assert.Equal(expected, ReplayExport.Spell(TimeSpan.FromSeconds(seconds)));
    }

    [AvaloniaFact]
    public void TheWindowsWordingIsAllRealLocalizationKeys()
    {
        using Stream stream = AssetLoader.Open(new Uri("avares://PixiEditor/Data/Localization/Languages/en.json"));
        using JsonDocument document = JsonDocument.Parse(stream);
        HashSet<string> keys = document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();

        string[] used =
        [
            "TIMELAPSE_EXPORT_REPLAY", "TIMELAPSE_EXPORT_CONFIRM", "TIMELAPSE_EXPORT_RENDERING",
            "TIMELAPSE_TARGET_LENGTH", "TIMELAPSE_LAST_FRAME_HOLD", "TIMELAPSE_SUMMARY_FRAMES",
            "TIMELAPSE_SUMMARY_LENGTH", "TIMELAPSE_SUMMARY_SIZE", "TIMELAPSE_SUMMARY_RENDER",
            "TIMELAPSE_FRAMES_OF", "TIMELAPSE_FRAMES_ALL", "TIMELAPSE_FRAMES_PLUS_HOLD",
            "TIMELAPSE_LENGTH_AT_FPS", "TIMELAPSE_RENDER_GUESS", "TIMELAPSE_RENDER_ESTIMATE",
            "TIMELAPSE_FRAMES_SKIPPED", "CANCEL"
        ];

        foreach (string key in used)
        {
            Assert.Contains(key, keys);
        }
    }
}
