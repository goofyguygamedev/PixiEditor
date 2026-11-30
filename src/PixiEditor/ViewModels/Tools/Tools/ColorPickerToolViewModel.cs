using System.ComponentModel;
using Avalonia.Input;
using PixiEditor.Models.Commands.Attributes.Commands;
using PixiEditor.Models.Handlers.Tools;
using PixiEditor.Models.Tools;
using Drawie.Numerics;
using PixiEditor.UI.Common.Localization;
using PixiEditor.ViewModels.Document;
using PixiEditor.ViewModels.Document.TransformOverlays;
using PixiEditor.ViewModels.Tools.ToolSettings.Toolbars;

namespace PixiEditor.ViewModels.Tools.Tools;

[Command.Tool(Key = Key.O, Transient = Key.LeftAlt)]
internal class ColorPickerToolViewModel : ToolViewModel, IColorPickerHandler
{
    private readonly string defaultReferenceActionDisplay = "COLOR_PICKER_ACTION_DISPLAY_DEFAULT";

    private readonly string defaultActionDisplay = "COLOR_PICKER_ACTION_DISPLAY_CANVAS_ONLY";

    private bool altIsDown;

    public override Type LayerTypeToCreateOnEmptyUse { get; } = null;
    public override bool HideHighlight => true;

    public override bool UsesColor => true;

    public override string ToolNameLocalizationKey => "COLOR_PICKER_TOOL";

    public override string DefaultIcon => PixiPerfectIcons.Picker;

    public override Type[]? SupportedLayerTypes { get; } = null; // all layer types are supported

    public override LocalizedString Tooltip => new("COLOR_PICKER_TOOLTIP", Shortcut);

    private bool pickFromCanvas = true;

    public bool PickFromCanvas
    {
        get => pickFromCanvas;
        private set
        {
            if (SetProperty(ref pickFromCanvas, value))
            {
                OnPropertyChanged(nameof(PickOnlyFromReferenceLayer));
            }
        }
    }

    private bool pickFromReferenceLayer = true;

    public bool PickFromReferenceLayer
    {
        get => pickFromReferenceLayer;
        private set
        {
            if (SetProperty(ref pickFromReferenceLayer, value))
            {
                OnPropertyChanged(nameof(PickOnlyFromReferenceLayer));
            }
        }
    }

    public bool PickOnlyFromReferenceLayer => !pickFromCanvas && pickFromReferenceLayer;

    [Settings.Enum("SCOPE_LABEL", DocumentScope.Canvas)]
    public DocumentScope Mode => GetValue<DocumentScope>();

    public ColorPickerToolViewModel()
    {
        Cursor = new Cursor(StandardCursorType.Cross);
        ActionDisplay = defaultActionDisplay;
        Toolbar = ToolbarFactory.Create<ColorPickerToolViewModel, EmptyToolbar>(this);
        ViewModelMain.Current.DocumentManagerSubViewModel.ActiveDocumentChanged += DocumentChanged;
    }

    private void DocumentChanged(object sender, DocumentChangedEventArgs e)
    {
        if (e.OldDocument != null)
        {
            e.OldDocument.ReferenceLayerViewModel.PropertyChanged -= ReferenceLayerChanged;
            e.OldDocument.TransformViewModel.PropertyChanged -= TransformViewModelOnPropertyChanged;
        }

        if (e.NewDocument != null)
        {
            e.NewDocument.ReferenceLayerViewModel.PropertyChanged += ReferenceLayerChanged;
            e.NewDocument.TransformViewModel.PropertyChanged += TransformViewModelOnPropertyChanged;
        }

        UpdateActionDisplay();
    }

    private void TransformViewModelOnPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DocumentTransformViewModel.TransformActive))
        {
            UpdateActionDisplay();
        }
    }

    private void ReferenceLayerChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ReferenceLayerViewModel.ReferenceTexture)
            or nameof(ReferenceLayerViewModel.ReferenceShapeBindable))
        {
            UpdateActionDisplay();
        }
    }

    private void UpdateActionDisplay()
    {
        // TODO: We probably need to create keyboard service to handle this
        /*bool ctrlDown = (Keyboard.Modifiers & KeyModifiers.Control) != 0;
        bool shiftDown = (Keyboard.Modifiers & KeyModifiers.Shift) != 0;*/

        UpdateActionDisplay(false, false);
    }

    private void UpdateActionDisplay(bool ctrlIsDown, bool shiftIsDown)
    {
        var document = ViewModelMain.Current.DocumentManagerSubViewModel.ActiveDocument;

        if (document == null)
        {
            return;
        }

        // Said first, because it is what the held key is about to do. Not while the picker is only
        // borrowed with Alt from another tool: there Alt is what fetched the picker, and the click
        // is an ordinary pick.
        if (altIsDown && !IsTransient)
        {
            ActionDisplay = "COLOR_PICKER_ACTION_DISPLAY_ADD_TO_PALETTE";
            return;
        }

        var documentBounds = new RectD(default, document.SizeBindable);
        var referenceLayer = document.ReferenceLayerViewModel;

        if (referenceLayer.ReferenceTexture == null || document.TransformViewModel.TransformActive ||
            !referenceLayer.ReferenceShapeBindable.Intersects(documentBounds))
        {
            PickFromCanvas = true;
            PickFromReferenceLayer = true;
            ActionDisplay = defaultActionDisplay;
            return;
        }

        if (ctrlIsDown)
        {
            PickFromCanvas = false;
            PickFromReferenceLayer = true;
            ActionDisplay = "COLOR_PICKER_ACTION_DISPLAY_REFERENCE_ONLY";
        }
        else if (shiftIsDown)
        {
            PickFromCanvas = true;
            PickFromReferenceLayer = false;
            ActionDisplay = "COLOR_PICKER_ACTION_DISPLAY_CANVAS_ONLY";
            return;
        }
        else
        {
            PickFromCanvas = true;
            PickFromReferenceLayer = true;
            ActionDisplay = defaultReferenceActionDisplay;
        }

        referenceLayer.RaiseShowHighestChanged();
    }

    public override void UseTool(VecD pos)
    {
        ViewModelMain.Current?.DocumentManagerSubViewModel.ActiveDocument?.Tools.UseColorPickerTool();
    }

    public override void KeyChanged(bool ctrlIsDown, bool shiftIsDown, bool altIsDown, Key argsKey)
    {
        this.altIsDown = altIsDown;
        UpdateActionDisplay(ctrlIsDown, shiftIsDown);
    }

    private readonly OverlaySuppression overlaySuppression = new();

    protected override void OnSelected(bool restoring)
    {
        if (ViewModelMain.Current.DocumentManagerSubViewModel.ActiveDocument == null)
            return;

        base.OnSelected(restoring);
        overlaySuppression.SuppressOn(ViewModelMain.Current.DocumentManagerSubViewModel.ActiveDocument, ToolName);
    }

    protected override void OnDeselecting(bool transient)
    {
        // Lifted from the document it was put on, and unconditionally: Alt makes this tool
        // transient, so the document can have been switched or closed in between, and leaving the
        // suppression behind kills every overlay on it - the brush's ghost outline included.
        overlaySuppression.Restore();

        if (ViewModelMain.Current.DocumentManagerSubViewModel.ActiveDocument == null)
            return;

        base.OnDeselecting(transient);
    }
}
