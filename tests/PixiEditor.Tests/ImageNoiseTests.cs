using Drawie.Backend.Core.ColorsImpl;
using PixiEditor.ChangeableDocument.Helpers;

namespace PixiEditor.Tests;

/// <summary>
/// Covers the noise filter on plain arrays: that it is the same every time it is asked, that the
/// settings do what they say, and that it keeps off the parts of the image it was told to leave.
/// </summary>
public class ImageNoiseTests
{
    private const int Side = 32;

    private static byte[] Grey(byte alpha = 255)
    {
        byte[] image = new byte[Side * Side * 4];
        for (int i = 0; i < image.Length; i += 4)
        {
            image[i] = image[i + 1] = image[i + 2] = 128;
            image[i + 3] = alpha;
        }

        return image;
    }

    private static NoiseStyle Style(
        NoiseMode mode = NoiseMode.Grain,
        NoiseDistribution distribution = NoiseDistribution.Uniform,
        double intensity = 0.25,
        double coverage = 1,
        double color = 0,
        int seed = 0,
        bool includeTransparent = false) =>
        new(mode, distribution, intensity, coverage, color, seed, includeTransparent);

    private static byte[] Render(NoiseStyle style, byte[]? image = null, double scale = 1) =>
        ImageNoise.Render(image ?? Grey(), Side, Side, style, Colors.Black, Colors.White, scale);

    [Fact]
    public void TheSameSeedGivesTheSamePixelsEveryTime()
    {
        // The whole reason the randomness is hashed from the position. A node is asked to render
        // again whenever the canvas redraws, and a grain that came out different each time would
        // crawl about the artwork.
        Assert.Equal(Render(Style()), Render(Style()));
    }

    [Fact]
    public void ADifferentSeedGivesADifferentPattern()
    {
        Assert.NotEqual(Render(Style(seed: 1)), Render(Style(seed: 2)));
    }

    [Theory]
    [InlineData(0, 0.5)]
    [InlineData(0.5, 0)]
    public void SettingsThatDoNothingGiveTheImageBackUnchanged(double intensity, double coverage)
    {
        // Not an empty result: a pixel effect that returns nothing is drawn as nothing, and this
        // one carries the artwork, so an intensity of zero would blank the layer.
        Assert.Equal(Grey(), Render(Style(intensity: intensity, coverage: coverage)));
    }

    [Theory]
    [InlineData(0.25)]
    [InlineData(0.5)]
    [InlineData(0.9)]
    public void CoverageDecidesHowMuchOfTheImageIsTouched(double coverage)
    {
        byte[] before = Grey();
        byte[] after = Render(Style(coverage: coverage, intensity: 1), before);

        double touched = Changed(before, after) / (double)(Side * Side);

        // Allowing for the spread of a few hundred coin flips, and for a pixel that was drawn a
        // deviation too small to shift a byte.
        Assert.InRange(touched, coverage - 0.1, coverage + 0.05);
    }

    [Fact]
    public void TransparentPixelsAreLeftAloneUnlessAskedFor()
    {
        byte[] empty = Grey(alpha: 0);

        Assert.Equal(empty, Render(Style(intensity: 1), empty));
        Assert.NotEqual(empty, Render(Style(intensity: 1, includeTransparent: true), empty));
    }

    [Fact]
    public void GrainLeavesTheAlphaAloneSoNothingSpillsOutsideTheDrawing()
    {
        byte[] before = Grey(alpha: 200);
        byte[] after = Render(Style(intensity: 1), before);

        for (int i = 3; i < after.Length; i += 4)
        {
            Assert.Equal(200, after[i]);
        }
    }

    [Fact]
    public void WithoutColourTheChannelsMoveTogether()
    {
        // Which is what keeps the hue: the pixel only gets lighter or darker. Mid grey and a
        // quarter intensity, so nothing reaches the ends of the range and gets clamped.
        byte[] before = Grey();
        byte[] after = Render(Style(color: 0), before);

        for (int offset = 0; offset < after.Length; offset += 4)
        {
            int red = after[offset] - before[offset];
            Assert.Equal(red, after[offset + 1] - before[offset + 1]);
            Assert.Equal(red, after[offset + 2] - before[offset + 2]);
        }
    }

    [Fact]
    public void WithColourTheChannelsGoTheirOwnWay()
    {
        byte[] before = Grey();
        byte[] after = Render(Style(color: 1), before);

        bool anyApart = false;
        for (int offset = 0; offset < after.Length && !anyApart; offset += 4)
        {
            anyApart = after[offset] != after[offset + 1] || after[offset + 1] != after[offset + 2];
        }

        Assert.True(anyApart, "every pixel stayed grey");
    }

    [Fact]
    public void SaltAndPepperLandsOnOneColourOrTheOther()
    {
        // Nothing in between is the point of it: at full strength each covered pixel is either the
        // From colour or the To colour, which is how you get dust and stars rather than a haze.
        byte[] after = Render(Style(NoiseMode.Replace, NoiseDistribution.SaltPepper, intensity: 1));

        for (int offset = 0; offset < after.Length; offset += 4)
        {
            Assert.True(after[offset] is 0 or 255, $"got {after[offset]}");
            Assert.Equal(after[offset], after[offset + 1]);
            Assert.Equal(after[offset], after[offset + 2]);
        }
    }

    [Fact]
    public void ReplaceMixesTowardsTheColoursItWasGiven()
    {
        byte[] before = Grey();
        byte[] after = ImageNoise.Render(before, Side, Side,
            Style(NoiseMode.Replace, intensity: 1), Colors.Red, Colors.Red);

        for (int offset = 0; offset < after.Length; offset += 4)
        {
            Assert.Equal(255, after[offset]);
            Assert.Equal(0, after[offset + 1]);
            Assert.Equal(0, after[offset + 2]);
        }
    }

    /// <summary>
    /// A preview drawn at half resolution asks for a quarter of the pixels, and is told so. The
    /// grain it gets has to be the artwork's grain rather than a finer one of its own, or it would
    /// change under the zoom and the preview would be a poor guide to what is being made.
    /// </summary>
    [Fact]
    public void TheGrainIsTheSameWhenTheCanvasIsDrawnSmaller()
    {
        const int half = Side / 2;

        byte[] full = ImageNoise.Render(Grey(), Side, Side, Style(), Colors.Black, Colors.White);

        byte[] smallInput = new byte[half * half * 4];
        for (int i = 0; i < smallInput.Length; i += 4)
        {
            smallInput[i] = smallInput[i + 1] = smallInput[i + 2] = 128;
            smallInput[i + 3] = 255;
        }

        byte[] small = ImageNoise.Render(smallInput, half, half, Style(), Colors.Black, Colors.White, scale: 2);

        for (int y = 0; y < half; y++)
        {
            for (int x = 0; x < half; x++)
            {
                int smallOffset = ((y * half) + x) * 4;
                int fullOffset = (((y * 2) * Side) + (x * 2)) * 4;
                Assert.Equal(full[fullOffset], small[smallOffset]);
            }
        }
    }

    [Fact]
    public void TheCoverageDrawIsNotTheStrengthDraw()
    {
        // Sharing one number between the two would mean every pixel that just scraped past the
        // coverage test was drawn nearly the same strength, and a low coverage would come out as
        // an even wash of identical dots rather than scattered grain.
        byte[] before = Grey();
        byte[] after = Render(Style(coverage: 0.2, intensity: 1), before);

        HashSet<int> deltas = new();
        for (int offset = 0; offset < after.Length; offset += 4)
        {
            int delta = after[offset] - before[offset];
            if (delta != 0)
            {
                deltas.Add(delta);
            }
        }

        Assert.True(deltas.Count > 20, $"only {deltas.Count} different strengths");
    }

    private static int Changed(byte[] before, byte[] after)
    {
        int changed = 0;
        for (int offset = 0; offset < before.Length; offset += 4)
        {
            if (before[offset] != after[offset]
                || before[offset + 1] != after[offset + 1]
                || before[offset + 2] != after[offset + 2])
            {
                changed++;
            }
        }

        return changed;
    }
}
