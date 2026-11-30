using Avalonia.Input;
using PixiEditor.ChangeableDocument.Actions.Generated;
using PixiEditor.ChangeableDocument.Actions.Undo;
using Drawie.Backend.Core.ColorsImpl;
using PixiEditor.ChangeableDocument.Changes.Drawing.FloodFill;
using PixiEditor.Extensions.CommonApi.Palettes;
using PixiEditor.Models.DocumentModels.UpdateableChangeExecutors.Features;
using PixiEditor.Helpers;
using PixiEditor.Models.Handlers;
using PixiEditor.Models.Handlers.Tools;
using PixiEditor.Models.Tools;
using Drawie.Numerics;
using PixiEditor.Models.Controllers.InputDevice;

namespace PixiEditor.Models.DocumentModels.UpdateableChangeExecutors;
#nullable enable

/// <summary>
/// Drives the Flood Fill tool. The fill stays live after the mouse is released, so the colour, the
/// tolerance and the other settings can be changed with the result on screen instead of having to
/// fill again to see what they do.
/// </summary>
/// <remarks>
/// Enter and Escape keep it, filling somewhere else keeps it and starts another, and undo while it
/// is live throws it away.
/// </remarks>
internal class FloodFillToolExecutor : UpdateableChangeExecutor, IMidChangeUndoableExecutor
{
    private IFloodFillToolHandler? tool;
    private IColorsHandler? colors;
    private Guid memberGuid;
    private bool drawOnMask;
    private int frame;
    private VecI lastPos;
    private bool finished;
    private (VecI Pos, FillAreaParameters Parameters)? lastSent;

    /// <summary>
    /// The settings tried since the click. Positions are deliberately not part of this: the fill
    /// follows the pointer while the button is held, and those are not adjustments to step back
    /// through.
    /// </summary>
    private readonly AdjustmentHistory<FillAreaParameters> history = new();

    /// <summary>
    /// Whether the colors were swapped when this fill last looked. Right-clicking swaps them so
    /// the fill uses the secondary color, and swaps them back on release; that restore must not be
    /// mistaken for the artist picking a new color.
    /// </summary>
    private bool colorsSwapped;

    public override ExecutorType Type => ExecutorType.ToolLinked;

    /// <summary>
    /// Only while the button is down. The fill stays open after that so its settings can be changed,
    /// and a tool sitting in that state must not hold the rest of the editor up.
    /// </summary>
    public override bool BlocksOtherActions => controller!.LeftMousePressed;

    /// <summary>
    /// True only while there is an adjustment to take back.
    /// </summary>
    /// <remarks>
    /// Saying true with nothing left meant handling the discard in here, by ending the change and
    /// then undoing it. Those need two flushes of the accumulator, and the second was dropped
    /// whenever the first was still running - the undo then sat in the queue doing nothing until
    /// the artist happened to do something else. Reporting false hands the keypress to the
    /// editor's own undo, which stops this executor and undoes the change the way it always did.
    /// </remarks>
    public bool CanUndo => history.CanStepBack;

    public bool CanRedo => false;

    public override ExecutionState Start()
    {
        tool = GetHandler<IFloodFillToolHandler>();
        colors = GetHandler<IColorsHandler>();
        IStructureMemberHandler? member = document!.SelectedStructureMember;

        if (tool is null || colors is null || member is null)
            return ExecutionState.Error;

        // Read now, not later: a right-click has already swapped the colors by the time the tool
        // starts, and this fill is meant to keep the color it opened with.
        colorsSwapped = colors.ColorsTempSwapped;

        drawOnMask = member is not ILayerHandler layer || layer.ShouldDrawOnMask;
        if (drawOnMask && !member.HasMaskBindable)
            return ExecutionState.Error;
        if (!drawOnMask && member is not ILayerHandler)
            return ExecutionState.Error;
        if (member.IsLockedBindable)
            return ExecutionState.Error;

        memberGuid = member.Id;
        frame = document.AnimationHandler.ActiveFrameBindable;
        lastPos = controller!.LastPixelPosition;

        Color color = colors.PrimaryColor;
        colors.AddSwatch(new PaletteColor(color.R, color.G, color.B));

        Send();
        return ExecutionState.Success;
    }

    public override void OnPixelPositionChange(VecI pos, MouseOnCanvasEventArgs args)
    {
        // Dragging keeps filling areas as it crosses them, as it always has. Moving the pointer
        // afterwards must not, or the live fill would wander off the area that was clicked.
        if (!controller!.LeftMousePressed)
            return;

        lastPos = pos;
        Send();
    }

    public override void OnMembersSelected(List<Guid> memberGuids)
    {
        // A live adjustment belongs to the layer it started on. Leaving it open after selecting
        // another layer made toolbar changes silently keep editing the old one.
        if (document!.SelectedStructureMember?.Id != memberGuid)
        {
            ForceStop();
            onEnded!(this);
        }
    }

    public override void OnSettingsChanged(string name, object value)
    {
        Send();
    }

    public override void OnColorChanged(Color color, bool primary)
    {
        if (colors is not null && colors.ColorsTempSwapped != colorsSwapped)
        {
            // The right-click swap going on or coming off. Filling again here is what painted the
            // primary color over a right-click fill the moment the button came up.
            colorsSwapped = colors.ColorsTempSwapped;
            return;
        }

        if (primary)
            Send();
    }

    public override void OnConvertedKeyDown(Key key)
    {
        if (key == Key.Enter)
            Finish();
    }

    public override void ForceStop()
    {
        internals!.ActionAccumulator.AddFinishedActions(new EndFillArea_Action());
    }

    public void OnMidChangeUndo()
    {
        // Steps back through the colors, tolerances and modes tried since the click. CanUndo has
        // already said there is one to take back.
        if (!history.TryStepBack(out FillAreaParameters previous))
        {
            return;
        }

        lastSent = (lastPos, previous);
        internals!.ActionAccumulator.AddActions(
            new FillArea_Action(memberGuid, lastPos, previous, drawOnMask, frame));

        // The swatch has to agree with the canvas. Taking a color change back while the picker
        // still shows the color that was undone leaves the two saying different things, and the
        // next stroke would use the one the artist thought they had just undone.
        if (colors is not null)
        {
            colors.PrimaryColor = previous.Color;
        }
    }

    public void OnMidChangeRedo()
    {
    }

    public bool IsFeatureEnabled<T>()
    {
        return typeof(T) == typeof(IMidChangeUndoableExecutor);
    }

    private void Finish()
    {
        if (finished)
            return;

        finished = true;
        ForceStop();
        onEnded!(this);
    }

    private void Send()
    {
        if (tool is null || colors is null)
            return;

        FillAreaParameters parameters = new(
            colors.PrimaryColor,
            tool.ConsiderAllLayers,
            tool.Tolerance,
            tool.FillMode,
            tool.ResultingContiguous);

        if (lastSent == (lastPos, parameters))
            return;

        lastSent = (lastPos, parameters);
        history.RecordIfChanged(parameters);
        internals!.ActionAccumulator.AddActions(
            new FillArea_Action(memberGuid, lastPos, parameters, drawOnMask, frame));
    }
}
