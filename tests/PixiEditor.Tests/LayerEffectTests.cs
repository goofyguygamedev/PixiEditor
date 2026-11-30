using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using Drawie.Backend.Core.ColorsImpl;
using PixiEditor.ChangeableDocument.Helpers;
using PixiEditor.Models.Commands.Attributes.Commands;
using PixiEditor.ViewModels.SubViewModels;
using PixiEditor.Views.Dialogs;

namespace PixiEditor.Tests;

/// <summary>
/// Covers the layer panel's effects: that the list the popup builds its rows from is complete and
/// honest, and that every effect in it actually changes the pixels it is given.
/// </summary>
public class LayerEffectTests
{
    private const int Side = 24;

    /// <summary>
    /// A full, opaque canvas whose colour changes from pixel to pixel. Deliberately not a flat
    /// field with a tidy block in it: a block sitting on the grid is unchanged by pixelating it,
    /// and a flat colour is unchanged by a median, so a neat test image hides effects that work.
    /// </summary>
    private static byte[] Artwork()
    {
        byte[] image = new byte[Side * Side * 4];
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                int offset = ((y * Side) + x) * 4;
                image[offset] = (byte)((x * 37) + (y * 11));
                image[offset + 1] = (byte)((x * 13) + (y * 53));
                image[offset + 2] = (byte)((x * 71) + (y * 29));
                image[offset + 3] = 255;
            }
        }

        return image;
    }

    /// <summary>
    /// A shape with empty space around it, which is what a glow needs: the light is made at the
    /// artwork's edge, so a layer with no edge in it has nothing to glow from.
    /// </summary>
    private static byte[] Sprite()
    {
        byte[] image = new byte[Side * Side * 4];
        for (int y = 7; y < 15; y++)
        {
            for (int x = 6; x < 15; x++)
            {
                int offset = ((y * Side) + x) * 4;
                image[offset] = (byte)(120 + (x * 3));
                image[offset + 1] = (byte)(90 + (y * 5));
                image[offset + 2] = 200;
                image[offset + 3] = 255;
            }
        }

        return image;
    }

    /// <summary>The image each effect is given: a glow needs an edge, the rest want a full canvas.</summary>
    private static byte[] ImageFor(LayerEffectKind kind) =>
        kind == LayerEffectKind.Glow ? Sprite() : Artwork();

    public static IEnumerable<object[]> EveryKind() =>
        Enum.GetValues<LayerEffectKind>().Select(kind => new object[] { kind });

    [Theory]
    [MemberData(nameof(EveryKind))]
    public void EveryEffectIsInTheListExactlyOnce(LayerEffectKind kind)
    {
        // The popup looks every effect up in this list, so one missing from it is a crash rather
        // than a gap.
        Assert.Single(LayerEffects.All.Where(effect => effect.Kind == kind));
    }

    [Theory]
    [MemberData(nameof(EveryKind))]
    public void EveryEffectDoesSomethingOnItsOwnDefaults(LayerEffectKind kind)
    {
        // Picking an effect from the dropdown has to show something straight away: an effect that
        // starts on settings that do nothing looks broken before the artist has touched anything.
        LayerEffectSettings defaults = LayerEffects.Defaults(kind);
        byte[] image = ImageFor(kind);

        Assert.False(LayerEffects.DoesNothing(defaults));
        Assert.NotEqual(image, LayerEffects.Apply(image, Side, Side, defaults));
    }

    [Theory]
    [MemberData(nameof(EveryKind))]
    public void EveryEffectGivesBackAnImageOfTheSameSize(LayerEffectKind kind)
    {
        byte[] result = LayerEffects.Apply(ImageFor(kind), Side, Side, LayerEffects.Defaults(kind));

        Assert.Equal(Side * Side * 4, result.Length);
    }

    [Fact]
    public void SettingsThatDoNothingGiveThePixelsBackUnchanged()
    {
        LayerEffectSettings settings = LayerEffects.Defaults(LayerEffectKind.Noise) with { Amount = 0 };

        Assert.True(LayerEffects.DoesNothing(settings));
        Assert.Equal(Artwork(), LayerEffects.Apply(Artwork(), Side, Side, settings));
    }

    [Fact]
    public void TheGlowOnlyEverAddsLight()
    {
        // It is screened over the artwork, as the glow node does it, so nothing it touches may come
        // out darker than it started.
        byte[] before = Sprite();
        byte[] after = LayerEffects.Apply(before, Side, Side,
            LayerEffects.Defaults(LayerEffectKind.Glow) with { Primary = Colors.White });

        for (int offset = 0; offset < before.Length; offset += 4)
        {
            Assert.True(after[offset] >= before[offset],
                $"pixel {offset / 4} went from {before[offset]} to {after[offset]}");
        }
    }

    [Fact]
    public void TheGlowReachesOutsideTheDrawing()
    {
        // The light has to open up pixels that were transparent, or an outer glow has nowhere to go.
        byte[] before = new byte[Side * Side * 4];
        for (int y = 10; y < 14; y++)
        {
            for (int x = 10; x < 14; x++)
            {
                int offset = ((y * Side) + x) * 4;
                before[offset] = before[offset + 1] = before[offset + 2] = 255;
                before[offset + 3] = 255;
            }
        }

        byte[] after = LayerEffects.Apply(before, Side, Side, LayerEffects.Defaults(LayerEffectKind.Glow));

        int outside = ((12 * Side) + 16) * 4;
        Assert.Equal(0, before[outside + 3]);
        Assert.True(after[outside + 3] > 0, "the glow stopped at the artwork's edge");
    }

    [Fact]
    public void NoiseIsTheSameEveryTimeForTheSameSeed()
    {
        LayerEffectSettings settings = LayerEffects.Defaults(LayerEffectKind.Noise) with { Seed = 7 };

        Assert.Equal(
            LayerEffects.Apply(Artwork(), Side, Side, settings),
            LayerEffects.Apply(Artwork(), Side, Side, settings));

        Assert.NotEqual(
            LayerEffects.Apply(Artwork(), Side, Side, settings),
            LayerEffects.Apply(Artwork(), Side, Side, settings with { Seed = 8 }));
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(1, 7)]
    [InlineData(5, 7)]
    public void NoiseStretchesSeededSamplesIndependentlyOnEachAxis(int horizontalLength, int verticalLength)
    {
        byte[] input = new byte[Side * Side * 4];
        Array.Fill(input, (byte)128);
        for (int alpha = 3; alpha < input.Length; alpha += 4)
        {
            input[alpha] = 255;
        }

        LayerEffectSettings settings = LayerEffects.Defaults(LayerEffectKind.Noise) with { Seed = 7, Size = 0.7 };
        byte[] singlePixelNoise = LayerEffects.Apply(input, Side, Side, settings);
        byte[] stretchedNoise = LayerEffects.Apply(input, Side, Side, settings with
        {
            HorizontalNoiseLength = horizontalLength,
            VerticalNoiseLength = verticalLength
        });

        Assert.NotEqual(singlePixelNoise, stretchedNoise);
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                int sampleOffset = (y / verticalLength * Side + x / horizontalLength) * 4;
                int outputOffset = (y * Side + x) * 4;
                Assert.True(singlePixelNoise.AsSpan(sampleOffset, 4).SequenceEqual(stretchedNoise.AsSpan(outputOffset, 4)),
                    $"Noise sample differs at ({x}, {y}).");
            }
        }
    }

    [Theory]
    [InlineData(NoiseTone.Lighten, false)]
    [InlineData(NoiseTone.Darken, false)]
    [InlineData(NoiseTone.Lighten, true)]
    [InlineData(NoiseTone.Darken, true)]
    public void NoiseToneConstrainsTheFinalColorEvenWithSaturation(NoiseTone tone, bool replace)
    {
        byte[] input = Artwork();
        LayerEffectSettings settings = LayerEffects.Defaults(LayerEffectKind.Noise) with
        {
            NoiseTone = tone,
            NoiseSaturation = 0.5,
            Flag = replace,
            Amount = 0.8,
            Extra = 0.75
        };

        byte[] result = LayerEffects.Apply(input, Side, Side, settings);

        Assert.NotEqual(input, result);
        for (int offset = 0; offset < input.Length; offset += 4)
        {
            Assert.Equal(input[offset + 3], result[offset + 3]);
            for (int channel = offset; channel < offset + 3; channel++)
            {
                if (tone == NoiseTone.Lighten)
                    Assert.InRange(result[channel], input[channel], byte.MaxValue);
                else
                    Assert.InRange(result[channel], byte.MinValue, input[channel]);
            }
        }
    }

    [Fact]
    public void SaturationChangesCoveredGrainAndLeavesOtherPixelsAlone()
    {
        byte[] input = Artwork();
        LayerEffectSettings settings = LayerEffects.Defaults(LayerEffectKind.Noise) with
        {
            Amount = 1,
            Flag = true,
            Size = 0.5,
            Primary = new Color(128, 64, 64),
            Secondary = new Color(128, 64, 64)
        };
        byte[] coverage = LayerEffects.Apply(input, Side, Side, settings);
        byte[] desaturated = LayerEffects.Apply(input, Side, Side, settings with { NoiseSaturation = -1 });
        byte[] saturated = LayerEffects.Apply(input, Side, Side, settings with { NoiseSaturation = 1 });

        Assert.NotEqual(coverage, desaturated);
        Assert.NotEqual(coverage, saturated);
        int untouched = 0;
        for (int offset = 0; offset < input.Length; offset += 4)
        {
            if (input.AsSpan(offset, 4).SequenceEqual(coverage.AsSpan(offset, 4)))
            {
                Assert.True(input.AsSpan(offset, 4).SequenceEqual(desaturated.AsSpan(offset, 4)));
                Assert.True(input.AsSpan(offset, 4).SequenceEqual(saturated.AsSpan(offset, 4)));
                untouched++;
                continue;
            }

            Assert.Equal(96, desaturated[offset]);
            Assert.Equal(96, desaturated[offset + 1]);
            Assert.Equal(96, desaturated[offset + 2]);
            Assert.Equal(192, saturated[offset]);
            Assert.Equal(0, saturated[offset + 1]);
            Assert.Equal(0, saturated[offset + 2]);
        }
        Assert.InRange(untouched, 1, Side * Side - 1);
    }

    [AvaloniaFact]
    public void EverySliderAndChoiceHasARealLocalizationKey()
    {
        HashSet<string> keys = EnglishKeys();

        foreach (LayerEffectInfo effect in LayerEffects.All)
        {
            Assert.Contains(effect.TitleKey, keys);

            foreach (string key in Labels(effect))
            {
                Assert.Contains(key, keys);
            }
        }
    }

    [AvaloniaFact]
    public void TheButtonOnEveryLayerRunsTheEffectCommand()
    {
        MethodInfo method = typeof(LayersViewModel).GetMethod(nameof(LayersViewModel.ApplyLayerEffect))!;

        Command.BasicAttribute attribute = method.GetCustomAttributes<Command.BasicAttribute>()
            .Single(command => command.InternalName == "PixiEditor.Layer.ApplyEffect");

        HashSet<string> keys = EnglishKeys();
        Assert.Contains(attribute.DisplayName.Key, keys);
        Assert.Contains(attribute.Description.Key, keys);

        // Without a CanExecute evaluator the command controller throws at startup.
        Assert.Equal("PixiEditor.HasDocument", attribute.CanExecute);
    }

    private static IEnumerable<string> Labels(LayerEffectInfo effect)
    {
        if (effect.Amount is { } amount) yield return amount.LabelKey;
        if (effect.Size is { } size) yield return size.LabelKey;
        if (effect.Extra is { } extra) yield return extra.LabelKey;
        if (effect.Steps is { } steps) yield return steps.LabelKey;
        if (effect.Kind == LayerEffectKind.Noise)
        {
            yield return "NOISE_HORIZONTAL_LENGTH_LABEL";
            yield return "NOISE_VERTICAL_LENGTH_LABEL";
            yield return "NOISE_TONE_LABEL";
            yield return "NOISE_TONE_BOTH";
            yield return "LIGHTEN_BLEND_MODE";
            yield return "DARKEN_BLEND_MODE";
            yield return "SATURATION";
        }
        if (effect.ChoiceLabelKey is { } choice) yield return choice;
        if (effect.FlagLabelKey is { } flag) yield return flag;
        if (effect.PrimaryLabelKey is { } primary) yield return primary;
        if (effect.SecondaryLabelKey is { } secondary) yield return secondary;

        foreach (string key in effect.ChoiceKeys ?? [])
        {
            yield return key;
        }
    }

    private static HashSet<string> EnglishKeys()
    {
        using Stream stream = AssetLoader.Open(new Uri("avares://PixiEditor/Data/Localization/Languages/en.json"));
        using JsonDocument document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject().Select(property => property.Name).ToHashSet();
    }
}

public class LayerEffectPopupTests : FullPixiEditorTest
{
    [AvaloniaFact]
    public void OnlyNoiseExposesItsToneSaturationAndLengthControls()
    {
        LayerEffectPopup popup = new();
        StackPanel rows = popup.FindControl<StackPanel>("NoiseOptions")!;
        ComboBox tone = popup.FindControl<ComboBox>("NoiseToneSelector")!;
        Slider saturation = popup.FindControl<Slider>("NoiseSaturationSlider")!;
        Slider horizontal = popup.FindControl<Slider>("HorizontalNoiseLengthSlider")!;
        Slider vertical = popup.FindControl<Slider>("VerticalNoiseLengthSlider")!;

        popup.EffectNames = LayerEffects.All.Select(effect => effect.TitleKey).ToList();
        var effects = LayerEffects.All.ToList();
        popup.SelectedEffect = effects.FindIndex(effect => effect.Kind == LayerEffectKind.Glow);
        Assert.False(rows.IsVisible);
        popup.SelectedEffect = effects.FindIndex(effect => effect.Kind == LayerEffectKind.Noise);
        Assert.True(rows.IsVisible);
        Assert.Equal(1, horizontal.Value);
        Assert.Equal(1, vertical.Value);
        Assert.Equal((int)NoiseTone.Both, tone.SelectedIndex);
        Assert.Equal(0, saturation.Value);

        horizontal.SetCurrentValue(Slider.ValueProperty, 8);
        vertical.SetCurrentValue(Slider.ValueProperty, 3);
        Assert.Equal(8, popup.HorizontalNoiseLength);
        Assert.Equal(3, popup.VerticalNoiseLength);
        tone.SetCurrentValue(ComboBox.SelectedIndexProperty, (int)NoiseTone.Lighten);
        saturation.SetCurrentValue(Slider.ValueProperty, 35);
        Assert.Equal((int)NoiseTone.Lighten, popup.NoiseToneIndex);
        Assert.Equal(35, popup.NoiseSaturationPercent);
    }
}
