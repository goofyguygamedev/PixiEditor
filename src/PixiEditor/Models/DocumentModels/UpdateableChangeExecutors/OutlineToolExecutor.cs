using Avalonia.Input;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument.Actions.Generated;
using PixiEditor.ChangeableDocument.Actions.Undo;
using PixiEditor.ChangeableDocument.Changes.Drawing;
using PixiEditor.ChangeableDocument.Helpers;
using PixiEditor.Models.DocumentModels.UpdateableChangeExecutors.Features;
using PixiEditor.Helpers;
using PixiEditor.Models.Handlers;
using PixiEditor.Models.Handlers.Tools;
using PixiEditor.Models.Tools;

namespace PixiEditor.Models.DocumentModels.UpdateableChangeExecutors;
#nullable enable

/// <summary>
/// Drives the Outline tool. The outline stays live after the click, so the toolbar settings can be
/// adjusted on the canvas. Clicking another shape applies the last one and starts a new outline, and
/// undo throws the live one away.
/// </summary>
internal class OutlineToolExecutor : UpdateableChangeExecutor, IMidChangeUndoableExecutor, IReaimableExecutor
{
    private IOutlineToolHandler? handler;
    private IColorsHandler? colors;
    private Guid memberGuid;
    private int frame;
    private bool hasSelection;
    private VecI clickPosition;
    private OutlineParameters? lastSent;

    private readonly AdjustmentHistory<OutlineParameters> history = new();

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
    public bool CanUndo => history.CanStepBack;
    public bool CanRedo => false;

    public override ExecutionState Start()
    {
        handler = GetHandler<IOutlineToolHandler>();
        colors = GetHandler<IColorsHandler>();

        if (handler is null || colors is null || document!.SelectedStructureMember is not ILayerHandler layer)
            return ExecutionState.Error;

        if (layer.IsLockedBindable || layer.ShouldDrawOnMask)
            return ExecutionState.Error;

        memberGuid = layer.Id;
        frame = document.AnimationHandler.ActiveFrameBindable;
        hasSelection = !document.SelectionPathBindable.IsEmpty;
        clickPosition = controller!.LastPixelPosition;

        SendParameters();
        return ExecutionState.Success;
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
        internals!.ActionAccumulator.AddFinishedActions(new EndOutlineShape_Action());
    }

    public void OnMidChangeUndo()
    {
        // Step back through the adjustments made since the click before giving up the outline
        // altogether, so each change the artist made is its own undo.
        if (!history.TryStepBack(out OutlineParameters previous))
        {
            return;
        }

        lastSent = previous;
        internals!.ActionAccumulator.AddActions(
            new OutlineShape_Action(memberGuid, clickPosition, previous, false, frame));
    }

    public void OnMidChangeRedo()
    {
    }

    public bool IsFeatureEnabled<T>()
    {
        // With a selection or the whole layer another click has nothing new to outline.
        if (typeof(T) == typeof(IReaimableExecutor))
            return hasSelection || handler?.Target == OutlineTarget.WholeLayer;

        return typeof(T) == typeof(IMidChangeUndoableExecutor);
    }

    private void SendParameters()
    {
        OutlineParameters parameters = new(
            new OutlineStyle((int)Math.Round(handler!.Thickness), handler.Position, handler.Corners, handler.Softness,
                handler.Falloff, (int)Math.Round(handler.Bands), handler.Pattern),
            handler.Target,
            handler.UseMainColor ? colors!.PrimaryColor : handler.CustomColor,
            handler.OutlineBlendMode,
            handler.Strength,
            handler.Tolerance);

        if (parameters == lastSent)
            return;

        lastSent = parameters;
        history.RecordIfChanged(parameters);
        internals!.ActionAccumulator.AddActions(new OutlineShape_Action(memberGuid, clickPosition, parameters, false, frame));
    }
}
