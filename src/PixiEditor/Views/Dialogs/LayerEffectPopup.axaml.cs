using Avalonia;
using Avalonia.Interactivity;
using Avalonia.Media;
using PixiEditor.ChangeableDocument.Helpers;
using PixiEditor.Helpers.Extensions;
using PixiEditor.Models.Handlers;
using PixiEditor.UI.Common.Localization;
using PixiEditor.ViewModels.Document;

namespace PixiEditor.Views.Dialogs;

/// <summary>
/// The layer panel's effects: pick one from the list, work the sliders against the canvas, and the
/// result goes into the layer's own pixels as one undo step.
/// </summary>
/// <remarks>
/// The same effects the graph offers as nodes, for the times when a node is more ceremony than the
/// job is worth. The popup uses <see cref="LayerEffects.All"/> for the shared effect settings.
/// </remarks>
internal partial class LayerEffectPopup : PixiEditorPopup
{
    public static readonly StyledProperty<int> SelectedEffectProperty =
        AvaloniaProperty.Register<LayerEffectPopup, int>(nameof(SelectedEffect));

    public static readonly StyledProperty<double> AmountProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(Amount));

    public static readonly StyledProperty<double> SizeProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(Size));

    public static readonly StyledProperty<double> ExtraProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(Extra));

    public static readonly StyledProperty<double> StepsProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(Steps));

    public static readonly StyledProperty<double> HorizontalNoiseLengthProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(HorizontalNoiseLength), 1);

    public static readonly StyledProperty<double> VerticalNoiseLengthProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(VerticalNoiseLength), 1);

    public static readonly StyledProperty<bool> HasNoiseOptionsProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(HasNoiseOptions));

    public static readonly StyledProperty<int> NoiseToneIndexProperty =
        AvaloniaProperty.Register<LayerEffectPopup, int>(nameof(NoiseToneIndex));

    public static readonly StyledProperty<double> NoiseSaturationPercentProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(NoiseSaturationPercent));

    public static readonly StyledProperty<double> SeedProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(Seed));

    public static readonly StyledProperty<int> ChoiceProperty =
        AvaloniaProperty.Register<LayerEffectPopup, int>(nameof(Choice));

    public static readonly StyledProperty<bool> FlagProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(Flag));

    public static readonly StyledProperty<Color> PrimaryProperty =
        AvaloniaProperty.Register<LayerEffectPopup, Color>(nameof(Primary), Colors.White);

    public static readonly StyledProperty<Color> SecondaryProperty =
        AvaloniaProperty.Register<LayerEffectPopup, Color>(nameof(Secondary), Colors.White);

    public static readonly StyledProperty<List<string>> EffectNamesProperty =
        AvaloniaProperty.Register<LayerEffectPopup, List<string>>(nameof(EffectNames), []);

    public static readonly StyledProperty<List<string>> ChoiceNamesProperty =
        AvaloniaProperty.Register<LayerEffectPopup, List<string>>(nameof(ChoiceNames), []);

    public static readonly StyledProperty<string> ScopeKeyProperty =
        AvaloniaProperty.Register<LayerEffectPopup, string>(nameof(ScopeKey), "QUICK_ADJUST_WHOLE_LAYER");

    public static readonly StyledProperty<string> AmountLabelProperty =
        AvaloniaProperty.Register<LayerEffectPopup, string>(nameof(AmountLabel), string.Empty);

    public static readonly StyledProperty<string> SizeLabelProperty =
        AvaloniaProperty.Register<LayerEffectPopup, string>(nameof(SizeLabel), string.Empty);

    public static readonly StyledProperty<string> ExtraLabelProperty =
        AvaloniaProperty.Register<LayerEffectPopup, string>(nameof(ExtraLabel), string.Empty);

    public static readonly StyledProperty<string> StepsLabelProperty =
        AvaloniaProperty.Register<LayerEffectPopup, string>(nameof(StepsLabel), string.Empty);

    public static readonly StyledProperty<string> ChoiceLabelProperty =
        AvaloniaProperty.Register<LayerEffectPopup, string>(nameof(ChoiceLabel), string.Empty);

    public static readonly StyledProperty<string> FlagLabelProperty =
        AvaloniaProperty.Register<LayerEffectPopup, string>(nameof(FlagLabel), string.Empty);

    public static readonly StyledProperty<string> PrimaryLabelProperty =
        AvaloniaProperty.Register<LayerEffectPopup, string>(nameof(PrimaryLabel), string.Empty);

    public static readonly StyledProperty<string> SecondaryLabelProperty =
        AvaloniaProperty.Register<LayerEffectPopup, string>(nameof(SecondaryLabel), string.Empty);

    public static readonly StyledProperty<double> AmountMinProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(AmountMin));

    public static readonly StyledProperty<double> AmountMaxProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(AmountMax), 1);

    public static readonly StyledProperty<double> SizeMinProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(SizeMin));

    public static readonly StyledProperty<double> SizeMaxProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(SizeMax), 1);

    public static readonly StyledProperty<double> ExtraMinProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(ExtraMin));

    public static readonly StyledProperty<double> ExtraMaxProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(ExtraMax), 1);

    public static readonly StyledProperty<double> StepsMinProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(StepsMin));

    public static readonly StyledProperty<double> StepsMaxProperty =
        AvaloniaProperty.Register<LayerEffectPopup, double>(nameof(StepsMax), 1);

    public static readonly StyledProperty<bool> HasAmountProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(HasAmount));

    public static readonly StyledProperty<bool> HasSizeProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(HasSize));

    public static readonly StyledProperty<bool> HasExtraProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(HasExtra));

    public static readonly StyledProperty<bool> HasStepsProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(HasSteps));

    public static readonly StyledProperty<bool> HasSeedProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(HasSeed));

    public static readonly StyledProperty<bool> HasChoiceProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(HasChoice));

    public static readonly StyledProperty<bool> HasFlagProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(HasFlag));

    public static readonly StyledProperty<bool> HasPrimaryProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(HasPrimary));

    public static readonly StyledProperty<bool> HasSecondaryProperty =
        AvaloniaProperty.Register<LayerEffectPopup, bool>(nameof(HasSecondary));

    /// <summary>The effect the window opens on, so the same one can be run again without hunting.</summary>
    private static LayerEffectKind lastKind = LayerEffectKind.Noise;

    private readonly DocumentViewModel? document;
    private readonly IStructureMemberHandler? member;

    /// <summary>True while the rows are being set up, so half-built settings are not previewed.</summary>
    private bool loading;

    /// <summary>Whether anything reached the document, so cancelling knows if there is work to undo.</summary>
    private bool previewed;

    private bool kept;

    public LayerEffectPopup()
    {
        InitializeComponent();
    }

    public LayerEffectPopup(DocumentViewModel document, IStructureMemberHandler member)
        : this()
    {
        this.document = document;
        this.member = member;

        ScopeKey = document.SelectionPathBindable.IsEmpty
            ? "QUICK_ADJUST_WHOLE_LAYER"
            : "QUICK_ADJUST_SELECTION";

        EffectNames = LayerEffects.All.Select(effect => new LocalizedString(effect.TitleKey).Value).ToList();

        int index = LayerEffects.All.ToList().FindIndex(effect => effect.Kind == lastKind);
        SelectedEffect = Math.Max(0, index);

        // The property only raises a change when it moves, so an effect that is already the
        // selected one has to be set up by hand.
        if (SelectedEffect == 0)
        {
            Load(LayerEffects.All[0]);
        }
    }

    public int SelectedEffect
    {
        get => GetValue(SelectedEffectProperty);
        set => SetValue(SelectedEffectProperty, value);
    }

    public double Amount
    {
        get => GetValue(AmountProperty);
        set => SetValue(AmountProperty, value);
    }

    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public double Extra
    {
        get => GetValue(ExtraProperty);
        set => SetValue(ExtraProperty, value);
    }

    public double Steps
    {
        get => GetValue(StepsProperty);
        set => SetValue(StepsProperty, value);
    }

    public double HorizontalNoiseLength
    {
        get => GetValue(HorizontalNoiseLengthProperty);
        set => SetValue(HorizontalNoiseLengthProperty, value);
    }

    public double VerticalNoiseLength
    {
        get => GetValue(VerticalNoiseLengthProperty);
        set => SetValue(VerticalNoiseLengthProperty, value);
    }

    public bool HasNoiseOptions
    {
        get => GetValue(HasNoiseOptionsProperty);
        private set => SetValue(HasNoiseOptionsProperty, value);
    }

    public int NoiseToneIndex
    {
        get => GetValue(NoiseToneIndexProperty);
        set => SetValue(NoiseToneIndexProperty, value);
    }

    public double NoiseSaturationPercent
    {
        get => GetValue(NoiseSaturationPercentProperty);
        set => SetValue(NoiseSaturationPercentProperty, value);
    }

    public IReadOnlyList<string> NoiseToneNames { get; } =
    [
        new LocalizedString("NOISE_TONE_BOTH").Value,
        new LocalizedString("LIGHTEN_BLEND_MODE").Value,
        new LocalizedString("DARKEN_BLEND_MODE").Value
    ];

    public double Seed
    {
        get => GetValue(SeedProperty);
        set => SetValue(SeedProperty, value);
    }

    public int Choice
    {
        get => GetValue(ChoiceProperty);
        set => SetValue(ChoiceProperty, value);
    }

    public bool Flag
    {
        get => GetValue(FlagProperty);
        set => SetValue(FlagProperty, value);
    }

    public Color Primary
    {
        get => GetValue(PrimaryProperty);
        set => SetValue(PrimaryProperty, value);
    }

    public Color Secondary
    {
        get => GetValue(SecondaryProperty);
        set => SetValue(SecondaryProperty, value);
    }

    public List<string> EffectNames
    {
        get => GetValue(EffectNamesProperty);
        set => SetValue(EffectNamesProperty, value);
    }

    public List<string> ChoiceNames
    {
        get => GetValue(ChoiceNamesProperty);
        set => SetValue(ChoiceNamesProperty, value);
    }

    public string ScopeKey
    {
        get => GetValue(ScopeKeyProperty);
        set => SetValue(ScopeKeyProperty, value);
    }

    public string AmountLabel
    {
        get => GetValue(AmountLabelProperty);
        set => SetValue(AmountLabelProperty, value);
    }

    public string SizeLabel
    {
        get => GetValue(SizeLabelProperty);
        set => SetValue(SizeLabelProperty, value);
    }

    public string ExtraLabel
    {
        get => GetValue(ExtraLabelProperty);
        set => SetValue(ExtraLabelProperty, value);
    }

    public string StepsLabel
    {
        get => GetValue(StepsLabelProperty);
        set => SetValue(StepsLabelProperty, value);
    }

    public string ChoiceLabel
    {
        get => GetValue(ChoiceLabelProperty);
        set => SetValue(ChoiceLabelProperty, value);
    }

    public string FlagLabel
    {
        get => GetValue(FlagLabelProperty);
        set => SetValue(FlagLabelProperty, value);
    }

    public string PrimaryLabel
    {
        get => GetValue(PrimaryLabelProperty);
        set => SetValue(PrimaryLabelProperty, value);
    }

    public string SecondaryLabel
    {
        get => GetValue(SecondaryLabelProperty);
        set => SetValue(SecondaryLabelProperty, value);
    }

    public double AmountMin
    {
        get => GetValue(AmountMinProperty);
        set => SetValue(AmountMinProperty, value);
    }

    public double AmountMax
    {
        get => GetValue(AmountMaxProperty);
        set => SetValue(AmountMaxProperty, value);
    }

    public double SizeMin
    {
        get => GetValue(SizeMinProperty);
        set => SetValue(SizeMinProperty, value);
    }

    public double SizeMax
    {
        get => GetValue(SizeMaxProperty);
        set => SetValue(SizeMaxProperty, value);
    }

    public double ExtraMin
    {
        get => GetValue(ExtraMinProperty);
        set => SetValue(ExtraMinProperty, value);
    }

    public double ExtraMax
    {
        get => GetValue(ExtraMaxProperty);
        set => SetValue(ExtraMaxProperty, value);
    }

    public double StepsMin
    {
        get => GetValue(StepsMinProperty);
        set => SetValue(StepsMinProperty, value);
    }

    public double StepsMax
    {
        get => GetValue(StepsMaxProperty);
        set => SetValue(StepsMaxProperty, value);
    }

    public bool HasAmount
    {
        get => GetValue(HasAmountProperty);
        set => SetValue(HasAmountProperty, value);
    }

    public bool HasSize
    {
        get => GetValue(HasSizeProperty);
        set => SetValue(HasSizeProperty, value);
    }

    public bool HasExtra
    {
        get => GetValue(HasExtraProperty);
        set => SetValue(HasExtraProperty, value);
    }

    public bool HasSteps
    {
        get => GetValue(HasStepsProperty);
        set => SetValue(HasStepsProperty, value);
    }

    public bool HasSeed
    {
        get => GetValue(HasSeedProperty);
        set => SetValue(HasSeedProperty, value);
    }

    public bool HasChoice
    {
        get => GetValue(HasChoiceProperty);
        set => SetValue(HasChoiceProperty, value);
    }

    public bool HasFlag
    {
        get => GetValue(HasFlagProperty);
        set => SetValue(HasFlagProperty, value);
    }

    public bool HasPrimary
    {
        get => GetValue(HasPrimaryProperty);
        set => SetValue(HasPrimaryProperty, value);
    }

    public bool HasSecondary
    {
        get => GetValue(HasSecondaryProperty);
        set => SetValue(HasSecondaryProperty, value);
    }

    private LayerEffectInfo Info =>
        LayerEffects.All[Math.Clamp(SelectedEffect, 0, LayerEffects.All.Count - 1)];

    private LayerEffectSettings Settings => new(
        Info.Kind,
        Amount,
        Size,
        Extra,
        (int)Math.Round(Steps),
        (int)Math.Round(Seed),
        Choice,
        Flag,
        Primary.ToColor(),
        Secondary.ToColor())
    {
        HorizontalNoiseLength = (int)Math.Round(HorizontalNoiseLength),
        VerticalNoiseLength = (int)Math.Round(VerticalNoiseLength),
        NoiseTone = (NoiseTone)Math.Clamp(NoiseToneIndex, 0, NoiseToneNames.Count - 1),
        NoiseSaturation = NoiseSaturationPercent / 100
    };

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == SelectedEffectProperty)
        {
            Load(Info);
            return;
        }

        if (change.Property == AmountProperty || change.Property == SizeProperty
                                              || change.Property == ExtraProperty
                                              || change.Property == StepsProperty
                                              || change.Property == HorizontalNoiseLengthProperty
                                              || change.Property == VerticalNoiseLengthProperty
                                              || change.Property == NoiseToneIndexProperty
                                              || change.Property == NoiseSaturationPercentProperty
                                              || change.Property == SeedProperty
                                              || change.Property == ChoiceProperty
                                              || change.Property == FlagProperty
                                              || change.Property == PrimaryProperty
                                              || change.Property == SecondaryProperty)
        {
            Preview();
        }
    }

    /// <summary>Puts up the rows this effect uses and starts it on its own defaults.</summary>
    private void Load(LayerEffectInfo info)
    {
        loading = true;

        HasAmount = info.Amount is not null;
        HasSize = info.Size is not null;
        HasExtra = info.Extra is not null;
        HasSteps = info.Steps is not null;
        HasSeed = info.UsesSeed;
        HasNoiseOptions = info.Kind == LayerEffectKind.Noise;
        HasChoice = info.ChoiceKeys is { Length: > 0 };
        HasFlag = info.FlagLabelKey is not null;
        HasPrimary = info.PrimaryLabelKey is not null;
        HasSecondary = info.SecondaryLabelKey is not null;

        AmountLabel = info.Amount?.LabelKey ?? string.Empty;
        SizeLabel = info.Size?.LabelKey ?? string.Empty;
        ExtraLabel = info.Extra?.LabelKey ?? string.Empty;
        StepsLabel = info.Steps?.LabelKey ?? string.Empty;
        ChoiceLabel = info.ChoiceLabelKey ?? string.Empty;
        FlagLabel = info.FlagLabelKey ?? string.Empty;
        PrimaryLabel = info.PrimaryLabelKey ?? string.Empty;
        SecondaryLabel = info.SecondaryLabelKey ?? string.Empty;

        AmountMin = info.Amount?.Min ?? 0;
        AmountMax = info.Amount?.Max ?? 1;
        SizeMin = info.Size?.Min ?? 0;
        SizeMax = info.Size?.Max ?? 1;
        ExtraMin = info.Extra?.Min ?? 0;
        ExtraMax = info.Extra?.Max ?? 1;
        StepsMin = info.Steps?.Min ?? 0;
        StepsMax = info.Steps?.Max ?? 1;

        ChoiceNames = (info.ChoiceKeys ?? []).Select(key => new LocalizedString(key).Value).ToList();

        LayerEffectSettings defaults = LayerEffects.Defaults(info.Kind);
        Amount = defaults.Amount;
        Size = defaults.Size;
        Extra = defaults.Extra;
        Steps = defaults.Steps;
        Seed = defaults.Seed;
        HorizontalNoiseLength = defaults.HorizontalNoiseLength;
        VerticalNoiseLength = defaults.VerticalNoiseLength;
        NoiseToneIndex = (int)defaults.NoiseTone;
        NoiseSaturationPercent = defaults.NoiseSaturation * 100;
        Choice = defaults.Choice;
        Flag = defaults.Flag;
        Primary = defaults.Primary.ToColor();
        Secondary = defaults.Secondary.ToColor();

        loading = false;
        Preview();
    }

    private void Preview()
    {
        if (document is null || member is null || loading || kept)
        {
            return;
        }

        if (!LayerEffects.DoesNothing(Settings))
        {
            previewed = true;
        }

        document.Operations.ApplyLayerEffect(member, Settings);
    }

    private void RerollButton_Click(object? sender, RoutedEventArgs e)
    {
        Seed = Random.Shared.Next(0, 1000);
    }

    private void ResetButton_Click(object? sender, RoutedEventArgs e)
    {
        Load(Info);
    }

    private void OkButton_Click(object? sender, RoutedEventArgs e)
    {
        if (document is not null && previewed)
        {
            document.Operations.EndLayerEffect(true);
        }

        lastKind = Info.Kind;
        kept = true;
        SetResultAndCloseCommand();
    }

    private void CancelButton_Click(object? sender, RoutedEventArgs e)
    {
        Discard();
        ClosePopup();
    }

    protected override void OnClosed(EventArgs e)
    {
        // Covers the window being closed by its own title bar rather than by a button.
        Discard();
        base.OnClosed(e);
    }

    private void Discard()
    {
        if (document is null || kept || !previewed)
        {
            return;
        }

        // Marked first: closing after the button has already discarded must not undo a second time.
        kept = true;
        document.Operations.EndLayerEffect(false);
    }
}
