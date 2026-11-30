using System.ComponentModel;
using DrawingApiBlendMode = Drawie.Backend.Core.Surfaces.BlendMode;

namespace PixiEditor.ChangeableDocument.Changeables.Brushes;

/// <summary>
/// How a brush stroke lands on the layer underneath it. Chosen in the toolbar, so it overrides
/// whatever the brush's own graph asks for.
/// </summary>
public enum BrushBlendMode
{
    [Description("BRUSH_BLEND_NORMAL")]
    Normal,

    [Description("BRUSH_BLEND_OVERWRITE")]
    Overwrite,

    [Description("BRUSH_BLEND_MULTIPLY")]
    Multiply,

    [Description("BRUSH_BLEND_SCREEN")]
    Screen,

    [Description("BRUSH_BLEND_ADD")]
    Add,

    [Description("BRUSH_BLEND_DARKEN")]
    Darken,

    [Description("BRUSH_BLEND_LIGHTEN")]
    Lighten,

    [Description("BRUSH_BLEND_DIFFERENCE")]
    Difference
}

/// <summary>
/// Turns a brush blend mode into the two blend modes the engine actually uses. There are two,
/// because a stroke is combined with the layer at two different moments.
/// </summary>
/// <remarks>
/// The image blend mode joins the finished stroke to the layer, once. The stamp blend mode joins
/// each dab to whatever the stroke has built up so far. Most modes belong at the image level: put
/// Multiply on the stamps instead and every place the brush crossed its own path would multiply
/// twice and come out darker than the rest of the line.
///
/// Overwrite needs both. On the stamps so each dab replaces what it covers rather than building up
/// over it - replacing twice is still replacing - and at the image level, because that is the only
/// blend point that touches the layer's own pixels. Src there means "this stroke carries the whole
/// layer", and the engine duly seeds the stroke with a copy of what is underneath, which is exactly
/// what overwriting wants: the dabs replace pixels of the layer itself, alpha included. With Src on
/// the stamps alone the dab kept its alpha inside the stroke, and the stroke was then composited
/// over the layer in the ordinary way - so painting a half-transparent colour over an opaque one
/// came out opaque, and overwrite looked like it did nothing at all. The pixel perfect pen, which
/// has only one blend point and sets Src there, was the one place it worked.
/// </remarks>
public static class BrushBlendModes
{
    public static DrawingApiBlendMode ToImageBlendMode(this BrushBlendMode mode, DrawingApiBlendMode brushDefault) =>
        mode switch
        {
            BrushBlendMode.Overwrite => DrawingApiBlendMode.Src,
            BrushBlendMode.Multiply => DrawingApiBlendMode.Multiply,
            BrushBlendMode.Screen => DrawingApiBlendMode.Screen,
            BrushBlendMode.Add => DrawingApiBlendMode.Plus,
            BrushBlendMode.Darken => DrawingApiBlendMode.Darken,
            BrushBlendMode.Lighten => DrawingApiBlendMode.Lighten,
            BrushBlendMode.Difference => DrawingApiBlendMode.Difference,
            _ => brushDefault
        };

    /// <summary>
    /// For the pixel perfect pen, which bypasses the brush engine and writes pixels itself. It has
    /// one blend point rather than two, and it is the image one.
    /// </summary>
    public static DrawingApiBlendMode ToPixelBlendMode(this BrushBlendMode mode) =>
        mode.ToImageBlendMode(DrawingApiBlendMode.SrcOver);

    public static DrawingApiBlendMode ToStampBlendMode(this BrushBlendMode mode, DrawingApiBlendMode brushDefault) =>
        mode switch
        {
            BrushBlendMode.Overwrite => DrawingApiBlendMode.Src,
            _ => brushDefault
        };
}
