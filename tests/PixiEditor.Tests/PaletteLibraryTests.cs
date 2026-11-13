using System.Text.Json;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using PixiEditor.Helpers;

namespace PixiEditor.Tests;

/// <summary>
/// Covers turning a typed palette name into a file name for the palette library, and the name
/// offered when saving one.
/// </summary>
public class PaletteLibraryTests
{
    [Fact]
    public void ADocumentsPaletteIsNamedAfterTheDocument()
    {
        Assert.Equal("hornet", PaletteLibrary.SuggestedName(@"C:\art\hornet.pixi", "Palette"));
    }

    [Fact]
    public void AnUnsavedDocumentFallsBackToTheGivenName()
    {
        Assert.Equal("Palette", PaletteLibrary.SuggestedName(null, "Palette"));
        Assert.Equal("Palette", PaletteLibrary.SuggestedName("   ", "Palette"));
    }

    [Fact]
    public void ANameThatNeedsNothingDoneToItComesBackUnchanged()
    {
        Assert.Equal("Meadow greens", PaletteLibrary.SanitizeName("Meadow greens"));
    }

    [Fact]
    public void SurroundingSpaceIsTrimmed()
    {
        Assert.Equal("Dusk", PaletteLibrary.SanitizeName("  Dusk  "));
    }

    [Fact]
    public void PathSeparatorsAreStripped()
    {
        // Otherwise the name would steer the save out of the palette folder. The dots in a
        // relative path are left alone, which is harmless once the separators holding them
        // together are gone: "....Temp" is just an odd file name in the palette folder.
        Assert.Equal("etcpasswd", PaletteLibrary.SanitizeName("/etc/passwd"));

        string climbed = PaletteLibrary.SanitizeName(@"..\..\Temp")!;

        Assert.Equal("....Temp", climbed);
        Assert.Equal(climbed, Path.GetFileName(climbed));
    }

    [Fact]
    public void ANameWithNothingUsableInItIsRejected()
    {
        Assert.Null(PaletteLibrary.SanitizeName("///"));
        Assert.Null(PaletteLibrary.SanitizeName(""));
        Assert.Null(PaletteLibrary.SanitizeName(null));
        Assert.Null(PaletteLibrary.SanitizeName("   "));
    }

    [Fact]
    public void AnOverLongNameIsCapped()
    {
        string name = PaletteLibrary.SanitizeName(new string('a', 120))!;

        Assert.Equal(PaletteLibrary.MaxNameLength, name.Length);
    }

    [Fact]
    public void CappingDoesNotLeaveATrailingSpace()
    {
        string tooLong = new string('a', PaletteLibrary.MaxNameLength) + "   tail";

        Assert.Equal(new string('a', PaletteLibrary.MaxNameLength), PaletteLibrary.SanitizeName(tooLong));
    }

    [Fact]
    public void ANameBecomesAPalFile()
    {
        Assert.Equal("Dusk.pal", PaletteLibrary.FileNameFor("Dusk"));
    }

    [Fact]
    public void ANameThatAlreadyEndsInPalIsNotDoubled()
    {
        Assert.Equal("Dusk.pal", PaletteLibrary.FileNameFor("Dusk.pal"));
        Assert.Equal("Dusk.PAL", PaletteLibrary.FileNameFor("Dusk.PAL"));
    }
}

/// <summary>
/// Covers the strings the palette library UI needs. A missing key shows the raw key name on a
/// button, and these are all on controls with no text of their own.
/// </summary>
public class PaletteLibraryStringTests : FullPixiEditorTest
{
    [AvaloniaFact]
    public void EveryNewPaletteLibraryStringExists()
    {
        HashSet<string> keys = EnglishKeys();

        string[] missing = new[]
            {
                "SAVE_PALETTE_TO_LIBRARY", "SAVE_PALETTE_TITLE", "PALETTE_NAME", "NEW_PALETTE_NAME",
                "PALETTE_NAME_INVALID", "PALETTE_ALREADY_EXISTS", "MY_PALETTES", "NO_SAVED_PALETTES",
                "EXPORT_PALETTE_TO_FILE", "IMPORT_PALETTE_FROM_FILE"
            }
            .Where(key => !keys.Contains(key))
            .ToArray();

        Assert.Empty(missing);
    }

    [AvaloniaFact]
    public void TheOverwriteQuestionNamesThePalette()
    {
        using Stream stream = AssetLoader.Open(new Uri("avares://PixiEditor/Data/Localization/Languages/en.json"));
        using JsonDocument document = JsonDocument.Parse(stream);

        Assert.Contains("{0}", document.RootElement.GetProperty("PALETTE_ALREADY_EXISTS").GetString()!);
    }

    private static HashSet<string> EnglishKeys()
    {
        using Stream stream = AssetLoader.Open(new Uri("avares://PixiEditor/Data/Localization/Languages/en.json"));
        using JsonDocument document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject().Select(property => property.Name).ToHashSet();
    }
}
