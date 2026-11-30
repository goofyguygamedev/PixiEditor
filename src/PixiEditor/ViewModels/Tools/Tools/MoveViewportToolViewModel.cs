using Avalonia.Input;
using PixiEditor.Models.Commands.Attributes.Commands;
using PixiEditor.UI.Common.Localization;
using PixiEditor.Models.Tools;
using PixiEditor.ViewModels.Document;

namespace PixiEditor.ViewModels.Tools.Tools;

[Command.Tool(Key = Key.H, Transient = Key.Space, TransientImmediate = true)]
internal class MoveViewportToolViewModel : ToolViewModel
{
    public override string ToolNameLocalizationKey => "MOVE_VIEWPORT_TOOL";
    public override Type[]? SupportedLayerTypes { get; } = null;
    public override Type LayerTypeToCreateOnEmptyUse { get; } = null;
    public override bool HideHighlight => true;
    public override LocalizedString Tooltip => new LocalizedString("MOVE_VIEWPORT_TOOLTIP", Shortcut);

    public override string DefaultIcon => PixiPerfectIcons.Hand;

    public override bool StopsLinkedToolOnUse => false;

    public MoveViewportToolViewModel()
    {
        Cursor = new Cursor(StandardCursorType.SizeAll);
        ActionDisplay = new LocalizedString("MOVE_VIEWPORT_ACTION_DISPLAY");
    }

    private readonly OverlaySuppression overlaySuppression = new();

    /// <summary>
    /// The document the transform subscription was made on, so it is taken off that one. The
    /// active document can have changed by the time this tool is deselected.
    /// </summary>
    private DocumentViewModel? subscribedDocument;

    protected override void OnSelected(bool restoring)
    {
        ActionDisplay = new LocalizedString("MOVE_VIEWPORT_ACTION_DISPLAY");

        DocumentViewModel? document = ViewModelMain.Current.DocumentManagerSubViewModel.ActiveDocument;
        if (document == null)
            return;

        overlaySuppression.SuppressOn(document, ToolName);
        subscribedDocument = document;
        document.TransformViewModel.TransformShowStateChanged += TransformViewModel_TransformActivated;
    }

    private void TransformViewModel_TransformActivated(bool activated)
    {
        // The transform owns the overlays while it is up, so this tool stands aside - on the
        // document it suppressed, not on whichever one is active now.
        if (activated)
        {
            overlaySuppression.Restore();
        }
        else
        {
            overlaySuppression.SuppressOn(subscribedDocument, ToolName);
        }
    }

    protected override void OnDeselecting(bool transient)
    {
        overlaySuppression.Restore();

        if (subscribedDocument != null)
        {
            subscribedDocument.TransformViewModel.TransformShowStateChanged -= TransformViewModel_TransformActivated;
            subscribedDocument = null;
        }

        if (ViewModelMain.Current.DocumentManagerSubViewModel.ActiveDocument == null)
            return;

        base.OnDeselecting(transient);
    }
}
