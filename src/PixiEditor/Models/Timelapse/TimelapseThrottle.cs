using PixiEditor.Extensions.CommonApi.UserPreferences.Settings.PixiEditor;

namespace PixiEditor.Models.Timelapse;

/// <summary>
/// Decides which completed actions are worth a frame.
/// </summary>
/// <remarks>
/// <para>
/// Under <see cref="TimelapseCaptureTrigger.OnActionComplete"/> a frame was taken for every
/// finished action - every stroke, every fill, every layer change. With
/// <see cref="TimelapseCaptureSource.WholeProgram"/> that means a screen grab through GDI each
/// time, which is far and away the most expensive part of recording. Taking one action in every
/// N spreads that cost out.
/// </para>
/// <para>
/// Nothing is permanently lost by skipping. The recorder's sweep timer is not throttled, so
/// whatever state the drawing is left in gets captured within one sweep interval; the only frames
/// dropped are intermediate steps between two captures, which is exactly what a replay can spare.
/// </para>
/// </remarks>
internal static class TimelapseThrottle
{
    /// <summary>One frame per action: the original behaviour, and the default.</summary>
    public const int MinEveryNth = 1;

    /// <summary>
    /// Beyond this the sweep is doing most of the capturing anyway, and the replay starts skipping
    /// whole passages of work rather than thinning them.
    /// </summary>
    public const int MaxEveryNth = 20;

    public static int Clamp(int everyNth) => Math.Clamp(everyNth, MinEveryNth, MaxEveryNth);

    /// <param name="actionsSinceCapture">
    /// Completed actions since the last captured frame, counting the one being decided now. One
    /// means "this is the first action since a frame was taken".
    /// </param>
    /// <param name="everyNth">
    /// How many actions one frame stands for. Out-of-range values are clamped rather than
    /// rejected, so a bad preference thins the recording instead of stopping it.
    /// </param>
    public static bool ShouldCapture(int actionsSinceCapture, int everyNth) =>
        actionsSinceCapture >= Clamp(everyNth);

    /// <summary>
    /// Whether the recorder's timer should look for a frame now.
    /// </summary>
    /// <remarks>
    /// The two triggers want opposite things from it. Recording while drawing, it is the capture
    /// and only means something during a stroke. Recording finished actions, it is a safety net
    /// between them: it used to take frames during a stroke as well, which hitched the pen every
    /// couple of seconds for a frame that setting promises not to take.
    /// </remarks>
    public static bool ShouldSweep(TimelapseCaptureTrigger trigger, bool midStroke) =>
        midStroke == (trigger == TimelapseCaptureTrigger.WhileDrawing);
}
