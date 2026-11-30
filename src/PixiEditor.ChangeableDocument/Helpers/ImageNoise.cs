using Drawie.Backend.Core.ColorsImpl;

namespace PixiEditor.ChangeableDocument.Helpers;

/// <summary>What the noise is made of.</summary>
public enum NoiseMode
{
    /// <summary>Nudges the pixels that are already there, the way film grain does.</summary>
    Grain,

    /// <summary>Replaces them with a colour drawn between the two given ones.</summary>
    Replace
}

/// <summary>How the random amount is drawn.</summary>
public enum NoiseDistribution
{
    /// <summary>Every amount equally likely. Harsh, and the one to reach for on pixel art.</summary>
    Uniform,

    /// <summary>Clustered around no change, with the odd strong pixel. Reads as film grain.</summary>
    Gaussian,

    /// <summary>Nothing in between: each covered pixel goes all the way one way or the other.</summary>
    SaltPepper
}

/// <summary>Which changes in brightness the noise may make.</summary>
public enum NoiseTone
{
    Both,
    Lighten,
    Darken
}

/// <summary>The look of a noise pass.</summary>
/// <param name="Mode">Nudge what is there, or replace it.</param>
/// <param name="Distribution">How the random amount is drawn.</param>
/// <param name="Intensity">
/// How far it goes, 0 to 1. In <see cref="NoiseMode.Grain"/> 1 is the full channel range; in
/// <see cref="NoiseMode.Replace"/> it is how much of the noise colour is mixed in.
/// </param>
/// <param name="Coverage">The share of pixels touched at all, 0 to 1.</param>
/// <param name="Color">
/// 0 keeps the three channels moving together, so only lightness changes and the hue survives; 1
/// draws each channel on its own, which is the speckled colour noise a camera makes. In between is
/// a mix of the two, which is what paint.net's colour saturation slider does.
/// </param>
/// <param name="Seed">Changes the pattern. The same seed always gives the same pixels.</param>
/// <param name="IncludeTransparent">
/// Whether noise may land on, and open up, transparent pixels. Off by default: on pixel art a grain
/// that lifts the alpha outside the drawing leaves a halo of stray dots around everything.
/// </param>
public readonly record struct NoiseStyle(
    NoiseMode Mode,
    NoiseDistribution Distribution,
    double Intensity,
    double Coverage,
    double Color,
    int Seed,
    bool IncludeTransparent)
{
    public int HorizontalLength { get; init; } = 1;
    public int VerticalLength { get; init; } = 1;
    public NoiseTone Tone { get; init; }

    /// <summary>Adjusts the saturation of the noise, from -1 to 1.</summary>
    public double Saturation { get; init; }
}

/// <summary>
/// Noise over an image, on plain arrays.
/// </summary>
/// <remarks>
/// The randomness is hashed from the position of each noise cell rather than drawn from a running
/// generator. A node's output is asked for again whenever the canvas redraws, at several
/// resolutions, and in no fixed order - a running generator would hand out different numbers every
/// time and the grain would crawl about the canvas. Hashing the position means the same cell
/// always gets the same number, so the result is a property of the image and the noise settings, which is
/// also what makes it worth caching.
/// </remarks>
public static class ImageNoise
{
    /// <summary>Lower bound on the sampled value, below which nothing is worth doing.</summary>
    private const double Epsilon = 0.0001;

    /// <summary>
    /// The noise applied, as straight-alpha RGBA. Settings that do nothing give the image back
    /// unchanged rather than nothing at all: a node that returns nothing draws nothing, and this
    /// one carries the artwork, so nothing would mean a blank layer at zero intensity.
    /// </summary>
    /// <param name="scale">
    /// How many document pixels one pixel of <paramref name="rgba"/> covers, so a preview rendered
    /// at half resolution draws the same grain as the artwork rather than a finer one of its own.
    /// </param>
    /// <param name="from">The colour the noise starts at, for <see cref="NoiseMode.Replace"/>.</param>
    /// <param name="to">The colour it reaches, for <see cref="NoiseMode.Replace"/>.</param>
    public static byte[] Render(byte[] rgba, int width, int height, NoiseStyle style, Color from, Color to,
        double scale = 1)
    {
        double coverage = Math.Clamp(style.Coverage, 0, 1);
        double intensity = Math.Clamp(style.Intensity, 0, 1);

        byte[] output = (byte[])rgba.Clone();

        if (coverage <= Epsilon || intensity <= Epsilon)
        {
            return output;
        }

        double colorAmount = Math.Clamp(style.Color, 0, 1);
        double saturation = Math.Clamp(style.Saturation, -1, 1) * intensity;
        double step = scale <= 0 ? 1 : scale;
        int horizontalLength = Math.Max(1, style.HorizontalLength);
        int verticalLength = Math.Max(1, style.VerticalLength);

        // Share the coverage and colour samples across each rectangle of document pixels.
        // Using document coordinates keeps the rectangles aligned when the preview is scaled down.
        for (int y = 0; y < height; y++)
        {
            int noiseY = (int)Math.Floor(y * step / verticalLength);
            for (int x = 0; x < width; x++)
            {
                int offset = ((y * width) + x) * 4;
                byte alpha = rgba[offset + 3];

                if (alpha == 0 && !style.IncludeTransparent)
                {
                    continue;
                }

                int noiseX = (int)Math.Floor(x * step / horizontalLength);

                if (Unit(noiseX, noiseY, style.Seed, 0) >= coverage)
                {
                    continue;
                }

                double shared = Sample(noiseX, noiseY, style.Seed, 1, style.Distribution);

                for (int channel = 0; channel < 3; channel++)
                {
                    double own = colorAmount <= Epsilon
                        ? shared
                        : Lerp(shared, Sample(noiseX, noiseY, style.Seed, channel + 2, style.Distribution),
                            colorAmount);

                    output[offset + channel] = style.Mode == NoiseMode.Grain
                        ? Nudge(rgba[offset + channel], own, intensity)
                        : Mix(rgba[offset + channel], Between(from, to, own, channel), intensity);
                }

                if (Math.Abs(saturation) > Epsilon)
                {
                    PixelAdjust.AdjustSaturation(output.AsSpan(offset, 3), saturation);
                }

                // Clamp after adjusting saturation since it can also move channels in either direction.
                if (style.Tone != NoiseTone.Both)
                {
                    for (int channel = offset; channel < offset + 3; channel++)
                    {
                        output[channel] = style.Tone == NoiseTone.Lighten
                            ? Math.Max(output[channel], rgba[channel])
                            : Math.Min(output[channel], rgba[channel]);
                    }
                }

                if (!style.IncludeTransparent)
                {
                    continue;
                }

                output[offset + 3] = style.Mode == NoiseMode.Grain
                    ? Nudge(alpha, shared, intensity)
                    : Mix(alpha, Between(from, to, shared, 3), intensity);
            }
        }

        return output;
    }

    /// <summary>
    /// A number in 0..1 for this cell and stream. The streams keep coverage and intensity separate
    /// so that low coverage does not bias how much the chosen pixels are changed.
    /// </summary>
    private static double Unit(int x, int y, int seed, int stream) =>
        Hash(x, y, seed, stream) / 4294967296d;

    /// <summary>The random amount for a channel, in -1..1.</summary>
    private static double Sample(int x, int y, int seed, int stream, NoiseDistribution distribution)
    {
        double unit = Unit(x, y, seed, stream);

        switch (distribution)
        {
            case NoiseDistribution.SaltPepper:
                return unit < 0.5 ? -1 : 1;

            case NoiseDistribution.Gaussian:
            {
                // Box-Muller, from this pixel's two numbers rather than a generator's next two.
                // Guarded away from zero because the log of it is not a number.
                double radius = Math.Sqrt(-2 * Math.Log(Math.Max(unit, 1e-9)));
                double angle = 2 * Math.PI * Unit(x, y, seed, stream + 64);

                // A third of the way out, so a little over 99 in 100 pixels land inside the range
                // and the clamp is not doing the shaping.
                return Math.Clamp(radius * Math.Cos(angle) / 3d, -1, 1);
            }

            default:
                return (unit * 2) - 1;
        }
    }

    /// <summary>Where <paramref name="amount"/> falls between the two colours, for one channel.</summary>
    private static byte Between(Color from, Color to, double amount, int channel)
    {
        double unit = (Math.Clamp(amount, -1, 1) + 1) / 2;
        return (byte)Math.Round(Lerp(ChannelOf(from, channel), ChannelOf(to, channel), unit));
    }

    private static byte ChannelOf(Color color, int channel) => channel switch
    {
        0 => color.R,
        1 => color.G,
        2 => color.B,
        _ => color.A
    };

    private static byte Nudge(byte value, double amount, double intensity) =>
        (byte)Math.Clamp(Math.Round(value + (amount * intensity * 255)), 0, 255);

    private static byte Mix(byte value, byte towards, double intensity) =>
        (byte)Math.Clamp(Math.Round(Lerp(value, towards, intensity)), 0, 255);

    private static double Lerp(double from, double to, double amount) => from + ((to - from) * amount);

    /// <summary>
    /// A hash of the cell's position, the seed and the stream, spread out well enough that
    /// neighbouring cells are unrelated. Multiplying coordinates by large odd constants and then
    /// mixing the bits down is the usual trick; without the mixing step the low bits stay in step
    /// and the noise comes out in visible diagonal stripes.
    /// </summary>
    private static uint Hash(int x, int y, int seed, int stream)
    {
        uint hash = (uint)x * 0x9E3779B1u;
        hash ^= (uint)y * 0x85EBCA77u;
        hash ^= (uint)seed * 0xC2B2AE3Du;
        hash ^= (uint)stream * 0x27D4EB2Fu;

        hash ^= hash >> 16;
        hash *= 0x7FEB352Du;
        hash ^= hash >> 15;
        hash *= 0x846CA68Bu;
        hash ^= hash >> 16;

        return hash;
    }
}
