namespace PixiEditor.Helpers;

/// <summary>
/// Names for palettes saved into the editor's own palette library.
/// </summary>
/// <remarks>
/// The library is a folder of .pal files, so a palette's name is a file name. Keeping that
/// conversion here means the dock can ask for a name without having to know it will become a path.
/// </remarks>
public static class PaletteLibrary
{
    /// <summary>Longest name kept, matching the cap the palettes browser puts on renaming.</summary>
    public const int MaxNameLength = 50;

    public const string Extension = ".pal";

    /// <summary>
    /// The name to offer when saving the palette of the document at
    /// <paramref name="documentFilePath"/>: the file's own name, since a palette is usually built
    /// for the piece it came from. <paramref name="fallback"/> covers a document never saved.
    /// </summary>
    public static string SuggestedName(string? documentFilePath, string fallback)
    {
        if (string.IsNullOrWhiteSpace(documentFilePath))
        {
            return fallback;
        }

        string name = Path.GetFileNameWithoutExtension(documentFilePath);
        string? sanitized = SanitizeName(name);

        return sanitized ?? fallback;
    }

    /// <summary>
    /// The given name reduced to something usable as a file name, or null when nothing usable is
    /// left and the caller should ask again rather than write a file somewhere unexpected.
    /// </summary>
    public static string? SanitizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        char[] invalid = Path.GetInvalidFileNameChars();
        string stripped = new(name.Where(c => !invalid.Contains(c) && c != Path.DirectorySeparatorChar && c != Path.AltDirectorySeparatorChar).ToArray());
        stripped = stripped.Trim();

        if (stripped.Length == 0)
        {
            return null;
        }

        if (stripped.Length > MaxNameLength)
        {
            // Trimmed again: cutting mid-name can leave a trailing space, which Windows drops from
            // a file name anyway and would make the saved palette's name not match what was typed.
            stripped = stripped[..MaxNameLength].Trim();
        }

        return stripped.Length == 0 ? null : stripped;
    }

    /// <summary>The file name a palette of this name is stored under.</summary>
    public static string FileNameFor(string name) =>
        name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ? name : name + Extension;
}
