using Avalonia.Input;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument.Actions.Generated;
using PixiEditor.ChangeableDocument.Actions.Undo;
using PixiEditor.ChangeableDocument.Changes.Drawing;
using PixiEditor.ChangeableDocument.Helpers;
using PixiEditor.Models.Controllers.InputDevice;
using PixiEditor.Models.DocumentModels.UpdateableChangeExecutors.Features;
using PixiEditor.Helpers;
using PixiEditor.Models.Handlers;
using PixiEditor.Models.Handlers.Tools;
using PixiEditor.Models.Tools;

namespace PixiEditor.Models.DocumentModels.UpdateableChangeExecutors;
#nullable enable

/// <summary>
/// Drives the Shade tool. The shade stays live after the mouse is released, so the toolbar settings
/// can be adjusted and seen on the canvas before it is applied.
/// </summary>
/// <remarks>
/// With a selection, pressing again re-aims the same shade. Without one, each click shades a new
/// region and applies the last. Enter or switching tools applies; undo throws the live shade away.
/// </remarks>
internal class ShadeToolExecutor : UpdateableChangeExecutor, IMidChangeUndoableExecutor, IReaimableExecutor
{
    /// <summary>Pointer travel, in pixels, before a drag counts as aiming.</summary>
    private const double AimThreshold = 3;

    private const float ShiftSnapDegrees = 45;

    private IShadeToolHandler? handler;
    private IColorsHandler? colors;
    private Guid memberGuid;
    private int frame;
    private bool hasSelection;

    private VecI clickPosition;
    private VecD aimOrigin;
    private bool aiming;
    private ShadeParameters? lastSent;

    private readonly AdjustmentHistory<ShadeParameters> history = new();

    public override ExecutorType Type => ExecutorType.ToolLinked;

    /// <summary>
    /// Only while the button is down. The tool stays open after that so its settings can be
    /// changed, and a tool sitting in that state must not hold the rest of the editor up.
    /// </summary>
    /// <remarks>
    /// Undo depends on this. Once there is no adjustment left to step back through, the keypress
    /// falls through to the editor's own undo - which refuses to run at all while a blocking
    /// change is active, so an undo over a still-open tool did nothing whatsoever.
    /// </remarks>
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
    public bool CanUndo => !aiming && history.CanStepBack;
    public bool CanRedo => false;

    public override ExecutionState Start()
    {
        handler = GetHandler<IShadeToolHandler>();
        colors = GetHandler<IColorsHandler>();

        if (handler is null || colors is null || document!.SelectedStructureMember is not ILayerHandler layer)
            return ExecutionState.Error;

        if (layer.IsLockedBindable || layer.ShouldDrawOnMask)
            return ExecutionState.Error;

        memberGuid = layer.Id;
        frame = document.AnimationHandler.ActiveFrameBindable;
        hasSelection = !document.SelectionPathBindable.IsEmpty;
        clickPosition = controller!.LastPixelPosition;
        aimOrigin = controller.LastPrecisePosition;
        aiming = controller.LeftMousePressed;

        SendParameters();
        return ExecutionState.Success;
    }

    public override void OnLeftMouseButtonDown(MouseOnCanvasEventArgs args)
    {
        aimOrigin = args.Point.PositionOnCanvas;
        aiming = true;
    }

    public override void OnPixelPositionChange(VecI pos, MouseOnCanvasEventArgs args)
    {
        if (!aiming || !controller!.LeftMousePressed)
            return;

        VecD drag = args.Point.PositionOnCanvas - aimOrigin;
        if (drag.Length < AimThreshold)
            return;

        // Screen Y runs downwards, and an angle of 90 means up.
        float angle = (float)(Math.Atan2(-drag.Y, drag.X) * 180 / Math.PI);
        angle = controller.ShiftPressed
            ? MathF.Round(angle / ShiftSnapDegrees) * ShiftSnapDegrees
            : MathF.Round(angle);

        handler!.SetAngle(((angle % 360) + 360) % 360);
        SendParameters();
    }

    public override void OnLeftMouseButtonUp(VecD pos)
    {
        aiming = false;
        if (lastSent is { } parameters)
        {
            history.RecordIfChanged(parameters);
        }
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
        SendParameters();
    }

    public override void OnColorChanged(Color color, bool primary)
    {
        if (primary)
            SendParameters();
    }

    public override void OnConvertedKeyDown(Key key)
    {
        if (key == Key.Enter)
        {
            ForceStop();
            onEnded!(this);
        }
    }

    public override void ForceStop()
    {
        internals!.ActionAccumulator.AddFinishedActions(new EndShadeRegion_Action());
    }

    public void OnMidChangeUndo()
    {
        // Step back through the adjustments made since the click before giving up the shade
        // altogether, so each change the artist made is its own undo.
        if (!history.TryStepBack(out ShadeParameters previous))
        {
            return;
        }

        lastSent = previous;
        internals!.ActionAccumulator.AddActions(
            new ShadeRegion_Action(memberGuid, clickPosition, previous, false, frame));
    }

    public void OnMidChangeRedo()
    {
    }

    public bool IsFeatureEnabled<T>()
    {
        if (typeof(T) == typeof(IReaimableExecutor))
            return hasSelection;

        return typeof(T) == typeof(IMidChangeUndoableExecutor);
    }

    private void SendParameters()
    {
        ShadeParameters parameters = new(
            new EdgeShadeShape(handler!.Angle, handler.Spread, (int)Math.Round(handler.Thickness), handler.Falloff,
                (int)Math.Round(handler.Bands)),
            handler.Strength,
            handler.ShadeBlendMode,
            handler.UseMainColor ? colors!.PrimaryColor : handler.CustomColor,
            handler.Tolerance);

        if (parameters == lastSent)
            return;

        lastSent = parameters;
        // Pointer moves only preview the gesture. The release records its final angle once;
        // otherwise undo has to walk through every angle crossed by a single drag.
        if (!aiming)
        {
            history.RecordIfChanged(parameters);
        }
        internals!.ActionAccumulator.AddActions(new ShadeRegion_Action(memberGuid, clickPosition, parameters, false, frame));
    }
}
