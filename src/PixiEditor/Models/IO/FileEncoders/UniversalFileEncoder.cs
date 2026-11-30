using Drawie.Backend.Core;
using Drawie.Backend.Core.Surfaces;
using Drawie.Backend.Core.Surfaces.ImageData;

namespace PixiEditor.Models.IO.FileEncoders;

public class UniversalFileEncoder : IFileEncoder
{
    public bool SupportsTransparency { get; }
    public EncodedImageFormat Format { get; set; }

    //TODO: Check if this is correct and exclude unsupported formats
    public UniversalFileEncoder(EncodedImageFormat format)
    {
        Format = format;
        SupportsTransparency = FormatSupportsTransparency(format);
    }

    // Both the snapshot and the buffer it encodes to are native objects. Written as one chain
    // neither of them was ever released, so every image saved left two behind for the garbage
    // collector, which frees them on the finalizer thread - the one place where releasing a Skia
    // object has no guarantee that what it belongs to is still there.
    public async Task SaveAsync(Stream stream, Surface bitmap)
    {
        using Image snapshot = bitmap.DrawingSurface.Snapshot();
        using ImgData encoded = snapshot.Encode(Format);
        await using Stream source = encoded.AsStream();
        await source.CopyToAsync(stream);
    }

    public void Save(Stream stream, Surface bitmap)
    {
        using Image snapshot = bitmap.DrawingSurface.Snapshot();
        using ImgData encoded = snapshot.Encode(Format);
        using Stream source = encoded.AsStream();
        source.CopyTo(stream);
    }

    private bool FormatSupportsTransparency(EncodedImageFormat format)
    {
        switch (format)
        {
            case EncodedImageFormat.Bmp:
                return false;
            case EncodedImageFormat.Gif:
                return true;
            case EncodedImageFormat.Ico:
                return true;
            case EncodedImageFormat.Jpeg:
                return false;
            case EncodedImageFormat.Png:
                return true;
            case EncodedImageFormat.Wbmp:
                return false;
            case EncodedImageFormat.Webp:
                return true;
            case EncodedImageFormat.Pkm:
                return false;
            case EncodedImageFormat.Ktx:
                return false;
            case EncodedImageFormat.Astc:
                return false; // not sure if astc is supported at all
            case EncodedImageFormat.Dng:
                return false; // not sure
            case EncodedImageFormat.Heif:
                return true;
            case EncodedImageFormat.Unknown:
                return false;
            default:
                throw new ArgumentOutOfRangeException(nameof(format), format, null);
        }
    }
}
