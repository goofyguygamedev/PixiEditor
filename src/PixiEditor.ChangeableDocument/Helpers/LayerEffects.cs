using Drawie.Backend.Core.ColorsImpl;

namespace PixiEditor.ChangeableDocument.Helpers;

/// <summary>The effects the layer panel's effect button offers.</summary>
public enum LayerEffectKind
{
    Noise,
    Glow,
    Vignette,
    Pixelate,
    MotionBlur,
    ZoomBlur,
    SpinBlur,
    ReduceNoise,
    ChromaticAberration,
    Dither
}

/// <summary>One number an effect takes, and what the artist should see it called.</summary>
public readonly record struct EffectSlider(string LabelKey, double Min, double Max, double Default);

/// <summary>
/// What one effect is called and which of <see cref="LayerEffectSettings"/>'s slots it uses, so the
/// popup can put up the right rows with the right names without knowing about any effect in
/// particular.
/// </summary>
public readonly record struct LayerEffectInfo(
    LayerEffectKind Kind,
    string TitleKey,
    EffectSlider? Amount = null,
    EffectSlider? Size = null,
    EffectSlider? Extra = null,
    EffectSlider? Steps = null,
    bool UsesSeed = false,
    string? ChoiceLabelKey = null,
    string[]? ChoiceKeys = null,
    string? FlagLabelKey = null,
    string? PrimaryLabelKey = null,
    string? SecondaryLabelKey = null);

/// <summary>
/// One effect's settings, as the layer panel sends them.
/// </summary>
/// <remarks>
/// The numbers are named for their part rather than for any effect's own idea of them - one
/// effect's Size is a radius, another's is a block - because a single bag has to carry whichever
/// effect is chosen and naming the slots after one of them would be a lie for the rest.
/// <see cref="LayerEffects.All"/> gives each slot its label.
/// </remarks>
public readonly record struct LayerEffectSettings(
    LayerEffectKind Kind,
    double Amount,
    double Size,
    double Extra,
    int Steps,
    int Seed,
    int Choice,
    bool Flag,
    Color Primary,
    Color Secondary)
{
    public int HorizontalNoiseLength { get; init; } = 1;
    public int VerticalNoiseLength { get; init; } = 1;
    public NoiseTone NoiseTone { get; init; }
    public double NoiseSaturation { get; init; }
}

/// <summary>
/// The effects the layer panel can put straight into a layer's pixels, and the pixel work behind
/// them.
/// </summary>
/// <remarks>
/// These are the same routines the effect nodes use. The difference is only where the result goes:
/// a node leaves the artwork alone and re-renders the effect for ever after, while this writes it
/// into the layer as one undo step and is then done with it. Both are worth having - the graph for
/// an effect you expect to keep adjusting, this for one you want to draw on top of afterwards.
/// </remarks>
public static class LayerEffects
{
    /// <summary>Every effect, in the order the dropdown shows them.</summary>
    public static IReadOnlyList<LayerEffectInfo> All { get; } =
    [
        new(LayerEffectKind.Noise, "FX_ADD_NOISE",
            Amount: new EffectSlider("NOISE_INTENSITY_LABEL", 0, 1, 0.25),
            Size: new EffectSlider("NOISE_COVERAGE_LABEL", 0, 1, 1),
            Extra: new EffectSlider("NOISE_COLOR_VARIATION_LABEL", 0, 1, 0.25),
            UsesSeed: true,
            ChoiceLabelKey: "NOISE_DISTRIBUTION_LABEL",
            ChoiceKeys:
            ["NOISE_DISTRIBUTION_UNIFORM", "NOISE_DISTRIBUTION_GAUSSIAN", "NOISE_DISTRIBUTION_SALT_PEPPER"],
            FlagLabelKey: "NOISE_MODE_REPLACE",
            PrimaryLabelKey: "NOISE_FROM_LABEL",
            SecondaryLabelKey: "NOISE_TO_LABEL"),

        new(LayerEffectKind.Glow, "FX_PIXEL_GLOW",
            Amount: new EffectSlider("SHADE_STRENGTH_LABEL", 0, 1, 1),
            Size: new EffectSlider("RADIUS", 1, 64, 6),
            Steps: new EffectSlider("SHADE_BANDS_LABEL", 2, 32, 3),
            ChoiceLabelKey: "SHADE_FALLOFF_LABEL",
            ChoiceKeys: ["SHADE_FALLOFF_HARD", "SHADE_FALLOFF_BANDS", "SHADE_FALLOFF_SMOOTH", "SHADE_FALLOFF_DITHERED"],
            FlagLabelKey: "GLOW_INSIDE_LABEL",
            PrimaryLabelKey: "COLOR"),

        new(LayerEffectKind.Vignette, "FX_VIGNETTE",
            Amount: new EffectSlider("SHADE_STRENGTH_LABEL", 0, 1, 0.6),
            Size: new EffectSlider("VIGNETTE_RADIUS_LABEL", 0, 1.5, 0.6),
            Extra: new EffectSlider("VIGNETTE_SOFTNESS_LABEL", 0, 1.5, 0.4)),

        new(LayerEffectKind.Pixelate, "FX_PIXELATE",
            Size: new EffectSlider("PIXELATE_SIZE_LABEL", 2, 64, 4)),

        new(LayerEffectKind.MotionBlur, "FX_MOTION_BLUR",
            Size: new EffectSlider("BLUR_LENGTH_LABEL", 1, 64, 8),
            Extra: new EffectSlider("ANGLE", 0, 360, 0)),

        new(LayerEffectKind.ZoomBlur, "FX_ZOOM_BLUR",
            Amount: new EffectSlider("BLUR_AMOUNT_LABEL", 0, 1, 0.2)),

        new(LayerEffectKind.SpinBlur, "FX_SPIN_BLUR",
            Amount: new EffectSlider("BLUR_DEGREES_LABEL", 0, 90, 10)),

        new(LayerEffectKind.ReduceNoise, "FX_REDUCE_NOISE",
            Size: new EffectSlider("VIGNETTE_RADIUS_LABEL", 1, 8, 1)),

        new(LayerEffectKind.ChromaticAberration, "FX_CHROMATIC",
            Size: new EffectSlider("CHROMATIC_X_LABEL", -16, 16, 1),
            Extra: new EffectSlider("CHROMATIC_Y_LABEL", -16, 16, 0)),

        new(LayerEffectKind.Dither, "FX_DITHER",
            Amount: new EffectSlider("DITHER_AMOUNT_LABEL", 0, 1, 1),
            Steps: new EffectSlider("DITHER_LEVELS_LABEL", 2, 32, 4),
            ChoiceLabelKey: "DITHER_MODE_LABEL",
            ChoiceKeys:
            [
                "DITHER_MODE_CHECKER", "DITHER_MODE_BAYER2", "DITHER_MODE_BAYER4", "DITHER_MODE_BAYER8",
                "DITHER_MODE_FLOYDSTEINBERG", "DITHER_MODE_ATKINSON"
            ])
    ];

    public static LayerEffectInfo InfoFor(LayerEffectKind kind) => All.First(effect => effect.Kind == kind);

    /// <summary>The settings an effect starts on when it is picked from the dropdown.</summary>
    public static LayerEffectSettings Defaults(LayerEffectKind kind)
    {
        LayerEffectInfo info = InfoFor(kind);

        return new LayerEffectSettings(
            kind,
            info.Amount?.Default ?? 0,
            info.Size?.Default ?? 0,
            info.Extra?.Default ?? 0,
            (int)Math.Round(info.Steps?.Default ?? 0),
            0,
            kind == LayerEffectKind.Noise ? (int)NoiseDistribution.Gaussian : 0,
            false,
            kind == LayerEffectKind.Glow ? Colors.White : Colors.Black,
            Colors.White);
    }

    /// <summary>Whether these settings would change anything, so a preview knows if it has work.</summary>
    public static bool DoesNothing(LayerEffectSettings settings) =>
        settings.Kind switch
        {
            LayerEffectKind.Noise => settings.Amount <= 0 || settings.Size <= 0,
            LayerEffectKind.Glow => settings.Amount <= 0 || settings.Size < 1,
            LayerEffectKind.Vignette => settings.Amount <= 0,
            LayerEffectKind.Pixelate => settings.Size < 2,
            LayerEffectKind.MotionBlur => settings.Size < 1,
            LayerEffectKind.ZoomBlur => settings.Amount <= 0,
            LayerEffectKind.SpinBlur => settings.Amount <= 0,
            LayerEffectKind.ReduceNoise => settings.Size < 1,
            LayerEffectKind.ChromaticAberration => settings.Size == 0 && settings.Extra == 0,
            LayerEffectKind.Dither => settings.Amount <= 0,
            _ => true
        };

    /// <summary>
    /// The effect applied, as straight-alpha RGBA the same size as what came in. Settings that do
    /// nothing give the pixels back unchanged rather than nothing at all.
    /// </summary>
    public static byte[] Apply(byte[] rgba, int width, int height, LayerEffectSettings settings)
    {
        if (DoesNothing(settings))
        {
            return (byte[])rgba.Clone();
        }

        switch (settings.Kind)
        {
            case LayerEffectKind.Noise:
            {
                NoiseStyle style = new(
                    settings.Flag ? NoiseMode.Replace : NoiseMode.Grain,
                    (NoiseDistribution)Math.Clamp(settings.Choice, 0, 2),
                    settings.Amount,
                    settings.Size,
                    settings.Extra,
                    settings.Seed,
                    IncludeTransparent: false)
                {
                    HorizontalLength = settings.HorizontalNoiseLength,
                    VerticalLength = settings.VerticalNoiseLength,
                    Tone = settings.NoiseTone,
                    Saturation = settings.NoiseSaturation
                };

                return ImageNoise.Render(rgba, width, height, style, settings.Primary, settings.Secondary);
            }

            case LayerEffectKind.Glow:
            {
                GlowStyle style = new((int)Math.Round(settings.Size), settings.Amount,
                    (ShadeFalloff)Math.Clamp(settings.Choice, 0, 3), Math.Max(2, settings.Steps),
                    OrderedDither.Bayer4, settings.Flag);

                byte[]? glow = PixelGlow.Render(rgba, width, height, style, settings.Primary);
                return glow is null ? (byte[])rgba.Clone() : Screen(rgba, glow);
            }

            case LayerEffectKind.Vignette:
                return PixelEffects.Vignette(rgba, width, height, settings.Size, settings.Extra, settings.Amount);

            case LayerEffectKind.Pixelate:
                return PixelEffects.Pixelate(rgba, width, height, (int)Math.Round(settings.Size));

            case LayerEffectKind.MotionBlur:
                return PixelEffects.MotionBlur(rgba, width, height, settings.Extra,
                    (int)Math.Round(settings.Size));

            case LayerEffectKind.ZoomBlur:
                return PixelEffects.ZoomBlur(rgba, width, height, 0.5, 0.5,
                    settings.Amount);

            case LayerEffectKind.SpinBlur:
                return PixelEffects.SpinBlur(rgba, width, height, 0.5, 0.5,
                    settings.Amount);

            case LayerEffectKind.ReduceNoise:
                return PixelEffects.Median(rgba, width, height, (int)Math.Round(settings.Size));

            case LayerEffectKind.ChromaticAberration:
                return PixelEffects.ChromaticAberration(rgba, width, height,
                    (int)Math.Round(settings.Size), (int)Math.Round(settings.Extra));

            case LayerEffectKind.Dither:
                return Ditherer.Apply(rgba, width, height, ToDitherMode(settings.Choice), null,
                    Math.Max(2, settings.Steps), settings.Amount) ?? (byte[])rgba.Clone();

            default:
                return (byte[])rgba.Clone();
        }
    }

    /// <summary>
    /// The dropdown leaves out <see cref="DitherMode.None"/>, which would be a dither that does not
    /// dither, so the choice is one short of the enum from there on.
    /// </summary>
    private static DitherMode ToDitherMode(int choice) =>
        (DitherMode)(Math.Clamp(choice, 0, 5) + 1);

    /// <summary>
    /// Lays the glow over the artwork the way the glow node does: screened, so it only ever adds
    /// light, and opening up the pixels around the drawing that the glow reaches into.
    /// </summary>
    private static byte[] Screen(byte[] rgba, byte[] glow)
    {
        byte[] output = (byte[])rgba.Clone();

        for (int offset = 0; offset < output.Length; offset += 4)
        {
            byte glowAlpha = glow[offset + 3];
            if (glowAlpha == 0)
            {
                continue;
            }

            byte sourceAlpha = rgba[offset + 3];
            double strength = glowAlpha / 255d;

            for (int channel = 0; channel < 3; channel++)
            {
                byte source = rgba[offset + channel];
                byte light = glow[offset + channel];

                // Where there is nothing underneath there is no colour to screen against: the pixel
                // takes the glow's own colour and only its alpha decides how much of it shows.
                double screened = sourceAlpha == 0
                    ? light
                    : 255 - ((255 - source) * (255 - light) / 255d);

                output[offset + channel] = (byte)Math.Clamp(
                    Math.Round(source + ((screened - source) * strength)), 0, 255);
            }

            output[offset + 3] = (byte)Math.Clamp(
                Math.Round(sourceAlpha + ((255 - sourceAlpha) * strength)), 0, 255);
        }

        return output;
    }
}
