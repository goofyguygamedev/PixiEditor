using Drawie.Backend.Core.ColorsImpl;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument.Helpers;
using BlendMode = PixiEditor.ChangeableDocument.Enums.BlendMode;

namespace PixiEditor.ChangeableDocument.Changes.Drawing;

/// <summary>Everything the Shade tool lets the artist choose.</summary>
public readonly record struct ShadeParameters(
    EdgeShadeShape Shape,
    double Strength,
    BlendMode BlendMode,
    Color Color,
    double Tolerance);

/// <summary>
/// Shades one region of a layer along its edge: the current selection if there is one, otherwise the
/// connected area of like colours under the pointer.
/// </summary>
/// <remarks>
/// The original pixels are read once, when the change starts, and every update re-shades from them.
/// That is what lets the angle and the other settings be adjusted live without the shade building up
/// on itself.
/// </remarks>
internal class ShadeRegion_UpdateableChange : LiveOverlayChange
{
    private VecI clickPos;
    private ShadeParameters parameters;

    [GenerateUpdateableChangeActions]
    public ShadeRegion_UpdateableChange(Guid memberGuid, VecI clickPos, ShadeParameters parameters, bool drawOnMask, int frame)
        : base(memberGuid, drawOnMask, frame)
    {
        this.clickPos = clickPos;
        this.parameters = parameters;
    }

    [UpdateChangeMethod]
    public void Update(VecI clickPos, ShadeParameters parameters)
    {
        this.clickPos = clickPos;
        this.parameters = parameters;
    }

    protected override byte[] BuildOverlay(out BlendMode blendMode)
    {
        blendMode = parameters.BlendMode;
        int[] region = Selection is { } selection
            ? EdgeShader.RegionFromMask(selection, Pixels)
            : EdgeShader.FloodRegion(Pixels, Width, Height, clickPos, parameters.Tolerance);
        float[] amounts = EdgeShader.Compute(region, Width, Height, parameters.Shape);
        Color color = parameters.Color;
        return EdgeShader.BuildOverlay(amounts, color.R, color.G, color.B, color.A, parameters.Strength);
    }
}
