using Drawie.Numerics;

namespace PixiEditor.Models.Timelapse;

/// <summary>What an export is going to produce, worked out before anything is encoded.</summary>
/// <param name="CapturedFrames">Frames the session has.</param>
/// <param name="UsedFrames">How many of them end up in the clip.</param>
/// <param name="HoldFrames">Extra copies of the last frame, for the hold at the end.</param>
/// <param name="Fps">The frame rate the clip is encoded at.</param>
/// <param name="DurationSeconds">How long the finished clip runs.</param>
/// <param name="OutputSize">The size it is encoded at.</param>
/// <param name="EstimatedRender">Roughly how long the rendering will take.</param>
/// <param name="EstimateIsAGuess">
/// True until this machine has actually rendered one, while the estimate is still built on a
/// figure picked out of the air rather than on anything measured here.
/// </param>
public readonly record struct ReplayExportPlan(
    int CapturedFrames,
    int UsedFrames,
    int HoldFrames,
    int Fps,
    double DurationSeconds,
    VecI OutputSize,
    TimeSpan EstimatedRender,
    bool EstimateIsAGuess)
{
    /// <summary>Whether the session has more frames than the clip can hold, so some are skipped.</summary>
    public bool FramesSkipped => CapturedFrames > UsedFrames;

    public int TotalFrames => UsedFrames + HoldFrames;
}

/// <summary>
/// Works out what an export will come to before it is started, so the window can say how long the
/// clip will run and roughly how long the wait will be.
/// </summary>
/// <remarks>
/// Every step here mirrors one in <see cref="TimelapseRecorder.ExportAsync"/>, and leans on that
/// class's own constants and helpers rather than copies of them, because a plan that quietly
/// disagreed with the export would be worse than no plan at all.
/// </remarks>
public static class ReplayExport
{
    /// <summary>
    /// Pixels a second to assume before this machine has rendered anything.
    /// </summary>
    /// <remarks>
    /// Deliberately on the pessimistic side. The work is not only the encoding: every frame is
    /// read back from a PNG and flattened onto its background first. An estimate that comes in
    /// under the real time reads as a stall, while one that comes in over reads as a pleasant
    /// surprise.
    /// </remarks>
    public const double AssumedPixelsPerSecond = 30_000_000;

    /// <summary>Fixed cost of starting the renderer, regardless of how much there is to render.</summary>
    private static readonly TimeSpan Startup = TimeSpan.FromSeconds(1);

    /// <param name="measuredPixelsPerSecond">
    /// What the last render on this machine managed, or zero if there has not been one.
    /// </param>
    public static ReplayExportPlan Plan(int capturedFrames, double targetDurationSeconds,
        double lastFrameSeconds, VecI frameSize, double measuredPixelsPerSecond)
    {
        int maxFrames = TimelapseRecorder.MaxExportFrames;
        if (targetDurationSeconds > 0)
        {
            maxFrames = Math.Clamp(
                (int)Math.Round(targetDurationSeconds * TimelapseRecorder.OutputFps),
                1,
                TimelapseRecorder.MaxExportFrames);
        }

        int used = Math.Clamp(capturedFrames, 0, maxFrames);

        // A handful of frames at the full rate would be over before it could be watched, so a very
        // short session is slowed down instead of being allowed to blink past.
        int fps = TimelapseRecorder.OutputFps;
        if (used > 0 && used / (double)TimelapseRecorder.OutputFps < TimelapseRecorder.MinReplaySeconds)
        {
            fps = Math.Max(1, (int)Math.Floor(used / TimelapseRecorder.MinReplaySeconds));
        }

        // With nothing captured there is nothing to hold on either. The exporter gives up before it
        // gets this far, and a plan promising a second of held nothing would be a lie about it.
        int hold = used == 0 ? 0 : TimelapseRecorder.HoldFrameCount(lastFrameSeconds, fps, used);
        int total = used + hold;

        VecI outputSize = TimelapseRecorder.GetExportSize(TimelapseRecorder.ToEvenSize(frameSize));

        bool guessing = measuredPixelsPerSecond <= 0;
        double rate = guessing ? AssumedPixelsPerSecond : measuredPixelsPerSecond;

        double pixels = (double)outputSize.X * outputSize.Y * total;
        TimeSpan estimate = Startup + TimeSpan.FromSeconds(pixels / Math.Max(1, rate));

        return new ReplayExportPlan(capturedFrames, used, hold, fps, total / (double)fps, outputSize,
            estimate, guessing);
    }

    /// <summary>
    /// What a finished render says about this machine's speed, to sharpen the next estimate.
    /// </summary>
    /// <remarks>
    /// Averaged with what was known before rather than replacing it, so one render that happened to
    /// share the machine with something heavy does not throw the next estimate out.
    /// </remarks>
    public static double LearnRate(double previousPixelsPerSecond, ReplayExportPlan plan, TimeSpan taken)
    {
        double seconds = taken.TotalSeconds - Startup.TotalSeconds;
        if (seconds <= 0 || plan.TotalFrames <= 0)
        {
            return previousPixelsPerSecond;
        }

        double measured = (double)plan.OutputSize.X * plan.OutputSize.Y * plan.TotalFrames / seconds;

        return previousPixelsPerSecond <= 0 ? measured : (previousPixelsPerSecond + measured) / 2;
    }

    /// <summary>A duration as mm:ss, or a count of seconds when it is under a minute.</summary>
    public static string Spell(TimeSpan time)
    {
        if (time.TotalSeconds < 1)
        {
            return "<1s";
        }

        if (time.TotalMinutes < 1)
        {
            return $"{Math.Round(time.TotalSeconds)}s";
        }

        return $"{(int)time.TotalMinutes}m {time.Seconds}s";
    }
}
