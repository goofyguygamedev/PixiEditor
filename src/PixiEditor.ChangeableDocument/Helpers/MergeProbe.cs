using ChunkyImageLib;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Numerics;

namespace PixiEditor.ChangeableDocument.Helpers;

/// <summary>
/// TEMPORARY diagnostic for the Merge Down / Ctrl+Z pixel contamination. Writes a fingerprint of
/// each layer's committed pixels at every stage of a merge and an undo, so the stage at which a
/// layer gains pixels that are not its own can be read off the log.
/// </summary>
/// <remarks>
/// The fault being chased: after undoing a Merge Down, the layer that was merged into comes back
/// with extra pixels baked in. It is not reproducible headlessly - 14 targeted cases and 64
/// adjacent-pair merges over the owner's own documents all come back pixel-identical - so the
/// trigger is somewhere only the running editor goes. Delete this file, and its call sites, once
/// the trigger is known.
/// </remarks>
public static class MergeProbe
{
    private static readonly object WriteLock = new();
    private static readonly string LogPath = BuildLogPath();

    private static string BuildLogPath()
    {
        try
        {
            string directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PixiEditor");
            Directory.CreateDirectory(directory);
            return Path.Combine(directory, "merge_probe.log");
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>Starts a new block in the log, so one reproduction can be told from the next.</summary>
    public static void Mark(string what) => Write("----", what);

    public static void Write(string tag, string message)
    {
        if (string.IsNullOrEmpty(LogPath))
            return;

        try
        {
            lock (WriteLock)
            {
                File.AppendAllText(LogPath,
                    $"{DateTime.Now:HH:mm:ss.fff} [{tag}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // A probe must never be the reason the editor misbehaves.
        }
    }

    /// <summary>
    /// A layer's committed pixels in one line: how many are opaque, where they are, and a hash
    /// that changes if any of them change. Only committed pixels, because that is what a merge
    /// snapshots and an undo restores.
    /// </summary>
    public static string Fingerprint(IReadOnlyChunkyImage? image)
    {
        if (image is null)
            return "none";

        try
        {
            RectI? bounds = image.FindTightCommittedBounds();
            if (bounds is null)
                return "empty";

            RectI rect = bounds.Value;
            int opaque = 0;
            uint hash = 2166136261;
            for (int y = rect.Top; y < rect.Bottom; y++)
            {
                for (int x = rect.Left; x < rect.Right; x++)
                {
                    Color pixel = image.GetCommittedPixel(new VecI(x, y));
                    if (pixel.A != 0)
                        opaque++;

                    unchecked
                    {
                        hash = (hash ^ pixel.R) * 16777619;
                        hash = (hash ^ pixel.G) * 16777619;
                        hash = (hash ^ pixel.B) * 16777619;
                        hash = (hash ^ pixel.A) * 16777619;
                    }
                }
            }

            return $"opaque={opaque} bounds={rect.X},{rect.Y} {rect.Width}x{rect.Height} hash={hash:x8}";
        }
        catch (Exception exception)
        {
            return $"unreadable ({exception.GetType().Name})";
        }
    }

    /// <summary>Short form of a guid, enough to follow one layer through a log.</summary>
    public static string Short(Guid id) => id.ToString()[..8];
}
