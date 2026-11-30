using PixiEditor.ChangeableDocument.Helpers;
using BlendMode = PixiEditor.ChangeableDocument.Enums.BlendMode;

namespace PixiEditor.ChangeableDocument.Changes.Drawing;

/// <summary>
/// Puts one of the layer effects into a layer's own pixels, or into just the selection when there
/// is one, and can be re-tuned live so the popup's sliders can be dragged against the canvas before
/// anything is committed.
/// </summary>
/// <remarks>
/// The same work the effect nodes do, landing somewhere else: in the layer, as one undo step, with
/// nothing left behind to re-render afterwards. Built on the live overlay so dragging a slider
/// re-renders the whole effect from the pixels as they were when the popup opened rather than from
/// the last preview, which would pile effect upon effect.
/// </remarks>
internal class ApplyLayerEffect_UpdateableChange : LiveOverlayChange
{
    private LayerEffectSettings settings;

    [GenerateUpdateableChangeActions]
    public ApplyLayerEffect_UpdateableChange(Guid memberGuid, LayerEffectSettings settings, bool drawOnMask, int frame)
        : base(memberGuid, drawOnMask, frame)
    {
        this.settings = settings;
    }

    [UpdateChangeMethod]
    public void Update(LayerEffectSettings settings)
    {
        this.settings = settings;
    }

    /// <summary>An effect changes the pixels that are there; it does not lay anything over them.</summary>
    protected override bool OverlayReplacesPixels => true;

    protected override byte[]? BuildOverlay(out BlendMode blendMode)
    {
        blendMode = BlendMode.Normal;

        if (LayerEffects.DoesNothing(settings))
        {
            return null;
        }

        byte[] effect = LayerEffects.Apply(Pixels, Width, Height, settings);
        KeepOutsideSelection(effect);
        return effect;
    }

    /// <summary>
    /// Puts the original pixels back everywhere outside the selection.
    /// </summary>
    /// <remarks>
    /// The effect is run over the whole layer first and masked afterwards rather than being handed
    /// the selection, so that a blur, a glow or an aberration at the selection's edge still draws
    /// on the pixels just outside it. Masking first would leave each of them fading into
    /// transparency along a straight line that has nothing to do with the artwork.
    /// </remarks>
    private void KeepOutsideSelection(byte[] effect)
    {
        if (Selection is null)
        {
            return;
        }

        for (int pixel = 0; pixel < Selection.Length; pixel++)
        {
            if (Selection[pixel])
            {
                continue;
            }

            Array.Copy(Pixels, pixel * 4, effect, pixel * 4, 4);
        }
    }
}
