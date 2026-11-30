using Avalonia.Headless.XUnit;
using Drawie.Backend.Core;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Backend.Core.Surfaces;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Numerics;
using PixiEditor.AnimationRenderer.FFmpeg;

namespace PixiEditor.Tests;

/// <summary>
/// Pins down who releases the native objects behind a render, after a crash that came of nobody
/// doing it: a leaked Skia image is freed on the finalizer thread, long after the code that made
/// it, and an access violation in there takes the process down with a stack that says nothing
/// about where it came from.
/// </summary>
public class NativeFrameOwnershipTests : FullPixiEditorTest
{
    private static Surface Red()
    {
        Surface surface = new(new VecI(8, 8));
        surface.DrawingSurface.Canvas.Clear(Colors.Red);
        return surface;
    }

    [AvaloniaFact]
    public void WrappingAFrameDoesNotTakeOwnershipOfItsImage()
    {
        // The video export disposes its own frames once the render is over, so an ImgFrame taking
        // the image with it would be a double release there. The timelapse export assumed the
        // opposite and leaked every frame of every replay; it now disposes them itself.
        using Surface surface = Red();
        using Image image = surface.DrawingSurface.Snapshot();

        ImgFrame frame = new(image);
        frame.Dispose();

        Assert.False(image.IsDisposed);
    }

    [AvaloniaFact]
    public void ReleasingAnEncodedBufferTwiceIsHarmless()
    {
        // Which is what makes the save paths safe to tighten up. Every ImgData has a finalizer
        // that disposes it again, so disposing one by hand means a second release later on the
        // finalizer thread, and that one has to be a no-op rather than a second free.
        using Surface surface = Red();
        using Image image = surface.DrawingSurface.Snapshot();

        ImgData encoded = image.Encode(EncodedImageFormat.Png);
        Assert.False(encoded.AsSpan().IsEmpty);

        encoded.Dispose();
        encoded.Dispose();
    }

    [AvaloniaFact]
    public void ReleasingAnImageTwiceIsHarmless()
    {
        using Surface surface = Red();
        Image image = surface.DrawingSurface.Snapshot();

        image.Dispose();
        image.Dispose();

        Assert.True(image.IsDisposed);
    }
}
