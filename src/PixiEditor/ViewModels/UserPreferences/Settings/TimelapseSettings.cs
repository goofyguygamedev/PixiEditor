using PixiEditor.Extensions.CommonApi.UserPreferences.Settings.PixiEditor;

namespace PixiEditor.ViewModels.UserPreferences.Settings;

/// <summary>
/// The Settings-window face of the timelapse recorder's options.
/// </summary>
/// <remarks>
/// These only write preferences. <see cref="SubViewModels.TimelapseViewModel"/> watches the same
/// settings and pushes them into the running recorder, so a change takes effect on the recording in
/// progress rather than at the next launch.
/// </remarks>
internal class TimelapseSettings : SettingsGroup
{
    public bool RecordingEnabled
    {
        get => PixiEditorSettings.Timelapse.Enabled.Value;
        set => RaiseAndUpdatePreference(PixiEditorSettings.Timelapse.Enabled, value);
    }

    public TimelapseCaptureTrigger CaptureTrigger
    {
        get => PixiEditorSettings.Timelapse.CaptureTrigger.Value;
        set
        {
            RaiseAndUpdatePreference(PixiEditorSettings.Timelapse.CaptureTrigger, value);
            OnPropertyChanged(nameof(IsDrawingIntervalRelevant));
            OnPropertyChanged(nameof(IsActionThrottleRelevant));
        }
    }

    /// <summary>
    /// Whether the drawing interval box is worth showing. It does nothing in
    /// <see cref="TimelapseCaptureTrigger.OnActionComplete"/>, and an enabled-looking field that is
    /// ignored is worse than no field.
    /// </summary>
    public bool IsDrawingIntervalRelevant =>
        CaptureTrigger == TimelapseCaptureTrigger.WhileDrawing;

    public double DrawingIntervalSeconds
    {
        get => PixiEditorSettings.Timelapse.DrawingIntervalSeconds.Value;
        set => RaiseAndUpdatePreference(
            PixiEditorSettings.Timelapse.DrawingIntervalSeconds,
            Math.Clamp(value, TimelapseOptionsRange.MinDrawingInterval, TimelapseOptionsRange.MaxDrawingInterval));
    }

    /// <summary>
    /// Whether the every-nth-action box applies. It only governs frames taken when an action
    /// finishes, so under <see cref="TimelapseCaptureTrigger.WhileDrawing"/> it would be a field
    /// that quietly does nothing.
    /// </summary>
    public bool IsActionThrottleRelevant =>
        CaptureTrigger == TimelapseCaptureTrigger.OnActionComplete;

    /// <summary>
    /// Completed actions per captured frame. Held as a double because the number box is one,
    /// and rounded on the way into the preference.
    /// </summary>
    public double CaptureEveryNthAction
    {
        get => PixiEditorSettings.Timelapse.CaptureEveryNthAction.Value;
        set => RaiseAndUpdatePreference(
            PixiEditorSettings.Timelapse.CaptureEveryNthAction,
            (int)Math.Clamp(Math.Round(value), TimelapseOptionsRange.MinEveryNth,
                TimelapseOptionsRange.MaxEveryNth));
    }

    public TimelapseCaptureSource CaptureSource
    {
        get => PixiEditorSettings.Timelapse.CaptureSource.Value;
        set => RaiseAndUpdatePreference(PixiEditorSettings.Timelapse.CaptureSource, value);
    }

    public TimelapseBackground Background
    {
        get => PixiEditorSettings.Timelapse.Background.Value;
        set => RaiseAndUpdatePreference(PixiEditorSettings.Timelapse.Background, value);
    }

    public double TargetDurationSeconds
    {
        get => PixiEditorSettings.Timelapse.TargetDurationSeconds.Value;
        set => RaiseAndUpdatePreference(
            PixiEditorSettings.Timelapse.TargetDurationSeconds, Math.Clamp(value, 1, 600));
    }

    /// <summary>Seconds the replay holds on the finished picture at the end. Zero holds nothing.</summary>
    public double LastFrameDurationSeconds
    {
        get => PixiEditorSettings.Timelapse.LastFrameDurationSeconds.Value;
        set => RaiseAndUpdatePreference(
            PixiEditorSettings.Timelapse.LastFrameDurationSeconds, Math.Clamp(value, 0, 30));
    }

    /// <summary>Whether the clip ends on the artwork alone, even when recording the whole window.</summary>
    public bool ArtOnlyLastFrame
    {
        get => PixiEditorSettings.Timelapse.ArtOnlyLastFrame.Value;
        set => RaiseAndUpdatePreference(PixiEditorSettings.Timelapse.ArtOnlyLastFrame, value);
    }
}

/// <summary>
/// The clamping bounds, mirrored here so the settings page does not have to reach into the
/// recorder's own types.
/// </summary>
internal static class TimelapseOptionsRange
{
    public const double MinDrawingInterval = 0.05;
    public const double MaxDrawingInterval = 10;

    public const int MinEveryNth = 1;
    public const int MaxEveryNth = 20;
}
