using PixiEditor.Models.Handlers.Toolbars;
using PixiEditor.Models.Handlers.Tools;
using PixiEditor.ViewModels.Tools.ToolSettings.Settings;

namespace PixiEditor.ViewModels.Tools.ToolSettings.Toolbars;

/// <summary>
/// Tidies up the line tools' settings after the toolbar factory has built them, where the generic
/// shape toolbar's idea of them does not fit a line.
/// </summary>
internal static class LineToolbarHelper
{
    /// <summary>Upper bound on curve points; past this the handles are unusably crowded.</summary>
    public const int MaxCurvePoints = 16;

    /// <summary>The thinnest line worth drawing.</summary>
    public const double MinStrokeWidth = 1;

    public static void ConfigureLineSettings(IToolbar toolbar)
    {
        ConfigureCurvePoints(toolbar);
        ConfigureStrokeWidth(toolbar);
    }

    /// <summary>
    /// The factory only knows the generic size-setting shape, which defaults to a "px" unit and a
    /// minimum of one - neither of which fits a count of control points that is allowed to be zero.
    /// </summary>
    private static void ConfigureCurvePoints(IToolbar toolbar)
    {
        if (toolbar.GetSetting(LineToolSettings.CurvePoints) is not SizeSettingViewModel curvePoints)
            return;

        curvePoints.Min = 0;
        curvePoints.Max = MaxCurvePoints;
        curvePoints.DecimalPlaces = 0;
        curvePoints.Unit = string.Empty;
    }

    /// <summary>
    /// Puts the stroke width's minimum back to one pixel.
    /// </summary>
    /// <remarks>
    /// The shape toolbar allows a stroke of zero on purpose, because a filled rectangle with no
    /// outline is a real thing to want. A line is nothing but its stroke, so zero there is a line
    /// that cannot be seen - and the slider went down to it, which is no use to anyone.
    /// </remarks>
    private static void ConfigureStrokeWidth(IToolbar toolbar)
    {
        if (toolbar.GetSetting(nameof(ShapeToolbar.ToolSize)) is not SizeSettingViewModel stroke)
            return;

        stroke.Min = MinStrokeWidth;

        if (stroke.Value < MinStrokeWidth)
        {
            stroke.Value = MinStrokeWidth;
        }
    }
}
