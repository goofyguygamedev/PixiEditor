using Avalonia.Input;
using PixiEditor.ChangeableDocument.Enums;
using PixiEditor.ChangeableDocument.Helpers;
using PixiEditor.Helpers;
using PixiEditor.Models.Commands.Attributes.Commands;
using PixiEditor.Models.Commands.Attributes.Evaluators;
using PixiEditor.Models.DocumentModels.UpdateableChangeExecutors.Features;
using Drawie.Numerics;
using PixiEditor.Models.Handlers.Tools;
using PixiEditor.ViewModels.Dock;
using PixiEditor.ViewModels.Document;
using PixiEditor.ViewModels.Tools.Tools;

namespace PixiEditor.ViewModels.SubViewModels;

[Command.Group("PixiEditor.Selection", "SELECTION")]
internal class SelectionViewModel : SubViewModel<ViewModelMain>
{
    public SelectionViewModel(ViewModelMain owner)
        : base(owner)
    {
    }

    [Command.Basic("PixiEditor.Selection.SelectAll", "SELECT_ALL", "SELECT_ALL_DESCRIPTIVE", CanExecute = "PixiEditor.HasDocument", Key = Key.A, Modifiers = KeyModifiers.Control,
        MenuItemPath = "SELECT/SELECT_ALL", MenuItemOrder = 8, Icon = PixiPerfectIcons.SelectAll, AnalyticsTrack = true)]
    public void SelectAll()
    {
        var doc = Owner.DocumentManagerSubViewModel.ActiveDocument;
        if (doc is null)
            return;

        var activeViewport = Owner.WindowSubViewModel.LastActiveViewport.RenderOutputName;
        var size = Owner.WindowSubViewModel.LastActiveViewport.GetRenderOutputSize();

        doc.Operations.Select(new RectI(0, 0, size.X, size.Y), activeViewport, SelectionMode.Add);
    }

    [Command.Basic("PixiEditor.Selection.Clear", "CLEAR_SELECTION", "CLEAR_SELECTION", CanExecute = "PixiEditor.Selection.IsNotEmpty", Key = Key.D, Modifiers = KeyModifiers.Control,
        MenuItemPath = "SELECT/DESELECT", MenuItemOrder = 9, Icon = PixiPerfectIcons.Deselect, AnalyticsTrack = true)]
    public void ClearSelection()
    {
        var doc = Owner.DocumentManagerSubViewModel.ActiveDocument;
        if (doc is null)
            return;
        doc.Operations.ClearSelection();
    }

    [Command.Basic("PixiEditor.Selection.InvertSelection", "INVERT_SELECTION", "INVERT_SELECTION_DESCRIPTIVE", CanExecute = "PixiEditor.Selection.IsNotEmpty", Key = Key.I, Modifiers = KeyModifiers.Control,
        MenuItemPath = "SELECT/INVERT", MenuItemOrder = 10, Icon = PixiPerfectIcons.Invert, AnalyticsTrack = true)]
    public void InvertSelection()
    {
        Owner.DocumentManagerSubViewModel.ActiveDocument?.Operations.InvertSelection();
    }

    [Command.Basic("PixiEditor.Selection.Grow", SelectionModification.Grow, "GROW_SELECTION", "GROW_SELECTION_DESCRIPTIVE", CanExecute = "PixiEditor.Selection.IsNotEmpty",
        MenuItemPath = "SELECT/SELECTION_MODIFY/GROW_SELECTION", MenuItemOrder = 16, Icon = PixiPerfectIcons.Square, AnalyticsTrack = true)]
    [Command.Basic("PixiEditor.Selection.Shrink", SelectionModification.Shrink, "SHRINK_SELECTION", "SHRINK_SELECTION_DESCRIPTIVE", CanExecute = "PixiEditor.Selection.IsNotEmpty",
        MenuItemPath = "SELECT/SELECTION_MODIFY/SHRINK_SELECTION", MenuItemOrder = 17, Icon = PixiPerfectIcons.Square, AnalyticsTrack = true)]
    [Command.Basic("PixiEditor.Selection.Border", SelectionModification.Border, "BORDER_SELECTION", "BORDER_SELECTION_DESCRIPTIVE", CanExecute = "PixiEditor.Selection.IsNotEmpty",
        MenuItemPath = "SELECT/SELECTION_MODIFY/BORDER_SELECTION", MenuItemOrder = 18, Icon = PixiPerfectIcons.Square, AnalyticsTrack = true)]
    public void ModifySelection(SelectionModification modification)
    {
        Owner.DocumentManagerSubViewModel.ActiveDocument?.Operations.ModifySelection(modification, 1);
    }

    [Evaluator.CanExecute("PixiEditor.Selection.IsNotEmpty",
        nameof(DocumentManagerViewModel.ActiveDocument),
        nameof(DocumentManagerViewModel.ActiveDocument.SelectionPathBindable),
        nameof(DocumentManagerViewModel.ActiveDocument.SelectionPathBindable.IsEmpty))]
    public bool SelectionIsNotEmpty()
    {
        return !Owner.DocumentManagerSubViewModel.ActiveDocument?.SelectionPathBindable?.IsEmpty ?? false;
    }

    [Evaluator.CanExecute("PixiEditor.Selection.IsNotEmptyAndHasMask", 
        nameof(DocumentManagerViewModel.ActiveDocument),
        nameof(DocumentManagerViewModel.ActiveDocument.SelectedStructureMember),
        nameof(DocumentManagerViewModel.ActiveDocument.SelectedStructureMember.HasMaskBindable))]
    public bool SelectionIsNotEmptyAndHasMask()
    {
        return SelectionIsNotEmpty() && (Owner.DocumentManagerSubViewModel.ActiveDocument?.SelectedStructureMember?.HasMaskBindable ?? false);
    }

    [Command.Basic("PixiEditor.Selection.TransformArea", "TRANSFORM_SELECTED_AREA", "TRANSFORM_SELECTED_AREA", CanExecute = "PixiEditor.Selection.IsNotEmpty", 
        Key = Key.T, Modifiers = KeyModifiers.Control, AnalyticsTrack = true)]
    public void TransformSelectedArea()
    {
        Owner.DocumentManagerSubViewModel.ActiveDocument?.Operations.TransformSelectedArea(false);
    }

    [Command.Basic("PixiEditor.Selection.NudgeSelectedObjectLeft", "NUDGE_SELECTED_LEFT", "NUDGE_SELECTED_LEFT", Key = Key.Left, Parameter = new int[] { -1, 0 }, Icon = PixiPerfectIcons.ChevronLeft, CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeSelectedObjectRight", "NUDGE_SELECTED_RIGHT", "NUDGE_SELECTED_RIGHT", Key = Key.Right, Parameter = new int[] { 1, 0 }, Icon = PixiPerfectIcons.ChevronRight, CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeSelectedObjectUp", "NUDGE_SELECTED_UP", "NUDGE_SELECTED_UP", Key = Key.Up, Parameter = new int[] { 0, -1 }, Icon = PixiPerfectIcons.ChevronUp, CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeSelectedObjectDown", "NUDGE_SELECTED_DOWN", "NUDGE_SELECTED_DOWN", Key = Key.Down, Parameter = new int[] { 0, 1 }, Icon = PixiPerfectIcons.ChevronDown, CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    public void NudgeSelectedObject(int[] dist)
    {
        Nudge(new VecI(dist[0], dist[1]));
    }

    [Command.Basic("PixiEditor.Selection.NudgeSelectedObjectLeftStep", "NUDGE_SELECTED_LEFT_STEP", "NUDGE_SELECTED_LEFT_STEP",
        Key = Key.Left, Modifiers = KeyModifiers.Shift, Parameter = new int[] { -1, 0 }, Icon = PixiPerfectIcons.ChevronLeft,
        CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject", ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeSelectedObjectRightStep", "NUDGE_SELECTED_RIGHT_STEP", "NUDGE_SELECTED_RIGHT_STEP",
        Key = Key.Right, Modifiers = KeyModifiers.Shift, Parameter = new int[] { 1, 0 }, Icon = PixiPerfectIcons.ChevronRight,
        CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject", ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeSelectedObjectUpStep", "NUDGE_SELECTED_UP_STEP", "NUDGE_SELECTED_UP_STEP",
        Key = Key.Up, Modifiers = KeyModifiers.Shift, Parameter = new int[] { 0, -1 }, Icon = PixiPerfectIcons.ChevronUp,
        CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject", ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeSelectedObjectDownStep", "NUDGE_SELECTED_DOWN_STEP", "NUDGE_SELECTED_DOWN_STEP",
        Key = Key.Down, Modifiers = KeyModifiers.Shift, Parameter = new int[] { 0, 1 }, Icon = PixiPerfectIcons.ChevronDown,
        CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject", ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    public void NudgeSelectedObjectByStep(int[] direction)
    {
        int step = NudgeStep;
        Nudge(new VecI(direction[0] * step, direction[1] * step));
    }

    /// <summary>
    /// Alt and an arrow key: the keyboard's way of doing what Alt and a drag do, which is to move
    /// the selected pixels in every raster layer the selection crosses rather than only in the
    /// layers picked in the panel.
    /// </summary>
    /// <remarks>
    /// These bindings had no counterpart: the nudges were bound to the arrows alone and to
    /// Shift+arrow, and a shortcut matches its modifiers exactly, so Alt+arrow matched nothing and
    /// did nothing at all. Without a selection they are an ordinary nudge, the same as an Alt drag
    /// with nothing selected.
    /// </remarks>
    [Command.Basic("PixiEditor.Selection.NudgeAllLayersLeft", "NUDGE_ALL_LAYERS_LEFT", "NUDGE_ALL_LAYERS_LEFT",
        Key = Key.Left, Modifiers = KeyModifiers.Alt, Parameter = new int[] { -1, 0 },
        Icon = PixiPerfectIcons.ChevronLeft, CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeAllLayersRight", "NUDGE_ALL_LAYERS_RIGHT", "NUDGE_ALL_LAYERS_RIGHT",
        Key = Key.Right, Modifiers = KeyModifiers.Alt, Parameter = new int[] { 1, 0 },
        Icon = PixiPerfectIcons.ChevronRight, CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeAllLayersUp", "NUDGE_ALL_LAYERS_UP", "NUDGE_ALL_LAYERS_UP",
        Key = Key.Up, Modifiers = KeyModifiers.Alt, Parameter = new int[] { 0, -1 },
        Icon = PixiPerfectIcons.ChevronUp, CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeAllLayersDown", "NUDGE_ALL_LAYERS_DOWN", "NUDGE_ALL_LAYERS_DOWN",
        Key = Key.Down, Modifiers = KeyModifiers.Alt, Parameter = new int[] { 0, 1 },
        Icon = PixiPerfectIcons.ChevronDown, CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    public void NudgeAllLayers(int[] dist)
    {
        Nudge(new VecI(dist[0], dist[1]), allLayers: true);
    }

    [Command.Basic("PixiEditor.Selection.NudgeAllLayersLeftStep", "NUDGE_ALL_LAYERS_LEFT_STEP",
        "NUDGE_ALL_LAYERS_LEFT_STEP", Key = Key.Left, Modifiers = KeyModifiers.Alt | KeyModifiers.Shift,
        Parameter = new int[] { -1, 0 }, Icon = PixiPerfectIcons.ChevronLeft,
        CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeAllLayersRightStep", "NUDGE_ALL_LAYERS_RIGHT_STEP",
        "NUDGE_ALL_LAYERS_RIGHT_STEP", Key = Key.Right, Modifiers = KeyModifiers.Alt | KeyModifiers.Shift,
        Parameter = new int[] { 1, 0 }, Icon = PixiPerfectIcons.ChevronRight,
        CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeAllLayersUpStep", "NUDGE_ALL_LAYERS_UP_STEP",
        "NUDGE_ALL_LAYERS_UP_STEP", Key = Key.Up, Modifiers = KeyModifiers.Alt | KeyModifiers.Shift,
        Parameter = new int[] { 0, -1 }, Icon = PixiPerfectIcons.ChevronUp,
        CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    [Command.Basic("PixiEditor.Selection.NudgeAllLayersDownStep", "NUDGE_ALL_LAYERS_DOWN_STEP",
        "NUDGE_ALL_LAYERS_DOWN_STEP", Key = Key.Down, Modifiers = KeyModifiers.Alt | KeyModifiers.Shift,
        Parameter = new int[] { 0, 1 }, Icon = PixiPerfectIcons.ChevronDown,
        CanExecute = "PixiEditor.Selection.CanNudgeSelectedObject",
        ShortcutContexts = [typeof(ViewportWindowViewModel), typeof(LayersDockViewModel)])]
    public void NudgeAllLayersByStep(int[] direction)
    {
        int step = NudgeStep;
        Nudge(new VecI(direction[0] * step, direction[1] * step), allLayers: true);
    }

    private void Nudge(VecI distance, bool allLayers = false)
    {
        DocumentViewModel? document = Owner.DocumentManagerSubViewModel.ActiveDocument;
        if (document is null)
        {
            return;
        }

        // The move tool hides its box whenever the chosen layers change - picking the layer to
        // move is enough to lose it - and only a click on the canvas used to bring it back. Put it
        // back here instead, so the arrow keys do not need the mouse first.
        if (!document.IsChangeFeatureActive<ITransformableExecutor>() && MoveToolIsReady(document))
        {
            document.Operations.TransformSelectedArea(true, allLayers);
        }

        document.Operations.NudgeSelectedObject(distance);
    }

    /// <summary>The move tool is in hand and there is something chosen for it to move.</summary>
    private bool MoveToolIsReady(DocumentViewModel document) =>
        Owner.ToolsSubViewModel.ActiveTool is IMoveToolHandler && document.SelectedStructureMember is not null;

    /// <summary>
    /// The Move tool's step setting, which is where an artist would look for it. Read through the
    /// tool rather than held here so the number in the toolbar is the number that moves things,
    /// whichever tool is in use when the arrow keys are pressed.
    /// </summary>
    private int NudgeStep
    {
        get
        {
            double step = Owner.ToolsSubViewModel.GetTool<MoveToolViewModel>()?.NudgeStep ?? 16;
            return Math.Max(1, (int)Math.Round(step));
        }
    }

    [Command.Basic("PixiEditor.Selection.NewToMask", SelectionMode.New, "MASK_FROM_SELECTION", "MASK_FROM_SELECTION_DESCRIPTIVE", CanExecute = "PixiEditor.Selection.IsNotEmpty",
        MenuItemPath = "SELECT/SELECTION_TO_MASK/TO_NEW_MASK", MenuItemOrder = 12, Icon = PixiPerfectIcons.NewMask, AnalyticsTrack = true)]
    [Command.Basic("PixiEditor.Selection.AddToMask", SelectionMode.Add, "ADD_SELECTION_TO_MASK", "ADD_SELECTION_TO_MASK", CanExecute = "PixiEditor.Selection.IsNotEmpty",
        MenuItemPath = "SELECT/SELECTION_TO_MASK/ADD_TO_MASK", MenuItemOrder = 13, Icon = PixiPerfectIcons.AddToMask, AnalyticsTrack = true)]
    [Command.Basic("PixiEditor.Selection.SubtractFromMask", SelectionMode.Subtract, "SUBTRACT_SELECTION_FROM_MASK", "SUBTRACT_SELECTION_FROM_MASK", CanExecute = "PixiEditor.Selection.IsNotEmptyAndHasMask",
        MenuItemPath = "SELECT/SELECTION_TO_MASK/SUBTRACT_FROM_MASK", MenuItemOrder = 14, Icon = PixiPerfectIcons.Subtract, AnalyticsTrack = true)]
    [Command.Basic("PixiEditor.Selection.IntersectSelectionMask", SelectionMode.Intersect, "INTERSECT_SELECTION_MASK", "INTERSECT_SELECTION_MASK", CanExecute = "PixiEditor.Selection.IsNotEmptyAndHasMask",
        MenuItemPath = "SELECT/SELECTION_TO_MASK/INTERSECT_WITH_MASK", MenuItemOrder = 15, Icon = PixiPerfectIcons.Intersect, AnalyticsTrack = true)]
    [Command.Filter("PixiEditor.Selection.ToMaskMenu", "SELECTION_TO_MASK", "SELECTION_TO_MASK", Key = Key.M, Modifiers = KeyModifiers.Control, AnalyticsTrack = true)]
    public void SelectionToMask(SelectionMode mode)
    {
        if (Owner.DocumentManagerSubViewModel.ActiveDocument is null)
            return;
        
        Owner.DocumentManagerSubViewModel.ActiveDocument.Operations.SelectionToMask(mode, Owner.DocumentManagerSubViewModel.ActiveDocument.AnimationDataViewModel.ActiveFrameBindable);
    }

    [Command.Basic("PixiEditor.Selection.CropToSelection", "CROP_TO_SELECTION", "CROP_TO_SELECTION_DESCRIPTIVE", CanExecute = "PixiEditor.Selection.IsNotEmpty",
        MenuItemPath = "SELECT/CROP_TO_SELECTION", MenuItemOrder = 11, Icon = PixiPerfectIcons.CropToSelection, AnalyticsTrack = true)]
    public void CropToSelection()
    {
        var document = Owner.DocumentManagerSubViewModel.ActiveDocument;
        
        document!.Operations.CropToSelection(document.AnimationDataViewModel.ActiveFrameBindable);
    }

    [Evaluator.CanExecute("PixiEditor.Selection.CanNudgeSelectedObject",
        nameof(DocumentManagerViewModel.ActiveDocument))]
    public bool CanNudgeSelectedObject(int[] dist)
    {
        DocumentViewModel? document = Owner.DocumentManagerSubViewModel.ActiveDocument;
        if (document is null)
        {
            return false;
        }

        return ArrowKeyNudge.ShouldMoveObject(
            document.IsChangeFeatureActive<ITransformableExecutor>(),
            Owner.ToolsSubViewModel.ActiveTool is IMoveToolHandler,
            document.SelectedStructureMember is not null);
    }
}
