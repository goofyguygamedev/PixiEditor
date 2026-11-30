using System.Diagnostics;
using Avalonia;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Drawie.Numerics;
using PixiEditor.Extensions.CommonApi.UserPreferences.Settings.PixiEditor;
using PixiEditor.Models.Timelapse;
using PixiEditor.UI.Common.Localization;

namespace PixiEditor.Views.Dialogs;

/// <summary>
/// What an export is going to do, before it does it: how much of the session goes in, how long the
/// clip will run, and roughly how long the wait will be.
/// </summary>
/// <remarks>
/// Exporting used to start the moment the menu item was clicked and give no sign of how long it
/// would take, which on a long session is several minutes of a window that looks hung. The numbers
/// come from <see cref="ReplayExport.Plan"/>, which follows the same arithmetic the exporter does.
/// </remarks>
internal partial class ReplayExportPopup : PixiEditorPopup
{
    public static readonly StyledProperty<double> TargetSecondsProperty =
        AvaloniaProperty.Register<ReplayExportPopup, double>(nameof(TargetSeconds), 30);

    public static readonly StyledProperty<double> HoldSecondsProperty =
        AvaloniaProperty.Register<ReplayExportPopup, double>(nameof(HoldSeconds), 1);

    public static readonly StyledProperty<string> FramesTextProperty =
        AvaloniaProperty.Register<ReplayExportPopup, string>(nameof(FramesText), string.Empty);

    public static readonly StyledProperty<string> LengthTextProperty =
        AvaloniaProperty.Register<ReplayExportPopup, string>(nameof(LengthText), string.Empty);

    public static readonly StyledProperty<string> SizeTextProperty =
        AvaloniaProperty.Register<ReplayExportPopup, string>(nameof(SizeText), string.Empty);

    public static readonly StyledProperty<string> RenderTextProperty =
        AvaloniaProperty.Register<ReplayExportPopup, string>(nameof(RenderText), string.Empty);

    public static readonly StyledProperty<bool> FramesSkippedProperty =
        AvaloniaProperty.Register<ReplayExportPopup, bool>(nameof(FramesSkipped));

    public static readonly StyledProperty<bool> IsRenderingProperty =
        AvaloniaProperty.Register<ReplayExportPopup, bool>(nameof(IsRendering));

    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<ReplayExportPopup, double>(nameof(Progress));

    private readonly int capturedFrames;
    private readonly VecI frameSize;

    /// <summary>Runs the export: target length, hold, progress. Gives back the file, or null.</summary>
    private readonly Func<double, double, Action<double>, Task<string?>>? export;

    public ReplayExportPopup()
    {
        InitializeComponent();
    }

    public ReplayExportPopup(int capturedFrames, VecI frameSize,
        Func<double, double, Action<double>, Task<string?>> export)
        : this()
    {
        this.capturedFrames = capturedFrames;
        this.frameSize = frameSize;
        this.export = export;

        TargetSeconds = Math.Clamp(PixiEditorSettings.Timelapse.TargetDurationSeconds.Value, 2, 120);
        HoldSeconds = Math.Clamp(PixiEditorSettings.Timelapse.LastFrameDurationSeconds.Value, 0, 10);

        Describe();
    }

    public double TargetSeconds
    {
        get => GetValue(TargetSecondsProperty);
        set => SetValue(TargetSecondsProperty, value);
    }

    public double HoldSeconds
    {
        get => GetValue(HoldSecondsProperty);
        set => SetValue(HoldSecondsProperty, value);
    }

    public string FramesText
    {
        get => GetValue(FramesTextProperty);
        set => SetValue(FramesTextProperty, value);
    }

    public string LengthText
    {
        get => GetValue(LengthTextProperty);
        set => SetValue(LengthTextProperty, value);
    }

    public string SizeText
    {
        get => GetValue(SizeTextProperty);
        set => SetValue(SizeTextProperty, value);
    }

    public string RenderText
    {
        get => GetValue(RenderTextProperty);
        set => SetValue(RenderTextProperty, value);
    }

    public bool FramesSkipped
    {
        get => GetValue(FramesSkippedProperty);
        set => SetValue(FramesSkippedProperty, value);
    }

    public bool IsRendering
    {
        get => GetValue(IsRenderingProperty);
        set => SetValue(IsRenderingProperty, value);
    }

    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    private ReplayExportPlan Plan => ReplayExport.Plan(capturedFrames, TargetSeconds, HoldSeconds, frameSize,
        PixiEditorSettings.Timelapse.RenderPixelsPerSecond.Value);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TargetSecondsProperty || change.Property == HoldSecondsProperty)
        {
            Describe();
        }
    }

    /// <summary>Puts the plan into words.</summary>
    private void Describe()
    {
        ReplayExportPlan plan = Plan;

        FramesText = plan.FramesSkipped
            ? new LocalizedString("TIMELAPSE_FRAMES_OF", plan.UsedFrames, plan.CapturedFrames).Value
            : new LocalizedString("TIMELAPSE_FRAMES_ALL", plan.UsedFrames).Value;

        if (plan.HoldFrames > 0)
        {
            FramesText += new LocalizedString("TIMELAPSE_FRAMES_PLUS_HOLD", plan.HoldFrames).Value;
        }

        LengthText = new LocalizedString("TIMELAPSE_LENGTH_AT_FPS",
            plan.DurationSeconds.ToString("N1"), plan.Fps).Value;

        SizeText = $"{plan.OutputSize.X} × {plan.OutputSize.Y}";

        string estimate = ReplayExport.Spell(plan.EstimatedRender);
        RenderText = plan.EstimateIsAGuess
            ? new LocalizedString("TIMELAPSE_RENDER_GUESS", estimate).Value
            : new LocalizedString("TIMELAPSE_RENDER_ESTIMATE", estimate).Value;

        FramesSkipped = plan.FramesSkipped;
    }

    private async void ExportButton_Click(object? sender, RoutedEventArgs e)
    {
        if (export is null || IsRendering)
        {
            return;
        }

        // Kept, so the settings page and the next export agree with what was just asked for.
        PixiEditorSettings.Timelapse.TargetDurationSeconds.Value = TargetSeconds;
        PixiEditorSettings.Timelapse.LastFrameDurationSeconds.Value = HoldSeconds;

        ReplayExportPlan plan = Plan;
        IsRendering = true;
        Progress = 0;

        Stopwatch watch = Stopwatch.StartNew();
        try
        {
            await export(TargetSeconds, HoldSeconds,
                progress => Dispatcher.UIThread.Post(() => Progress = progress));

            watch.Stop();

            // What it actually took is the best guide to what the next one will take.
            PixiEditorSettings.Timelapse.RenderPixelsPerSecond.Value = ReplayExport.LearnRate(
                PixiEditorSettings.Timelapse.RenderPixelsPerSecond.Value, plan, watch.Elapsed);
        }
        finally
        {
            IsRendering = false;
        }

        SetResultAndCloseCommand();
    }

    private void CancelButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsRendering)
        {
            return;
        }

        ClosePopup();
    }
}
