using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Drawie.Backend.Core;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.Helpers;
using PixiEditor.Models.Timelapse;
using PixiEditor.ViewModels.Document;

namespace PixiEditor.Tests;

/// <summary>
/// Covers handing a captured frame to another thread to encode. Encoding on the UI thread froze
/// the editor for a quarter of a second at the end of every stroke on a large canvas.
/// </summary>
public class TimelapseCaptureTests : FullPixiEditorTest
{
    private static readonly Color Orange = new(255, 128, 0);

    [AvaloniaFact]
    public void AFrameCanBeEncodedOnAnotherThreadAfterTheDocumentIsGone()
    {
        VecI size = new(16);
        using Surface art = new(size);
        art.DrawingSurface.Canvas.Clear(Orange);

        Func<byte[]>? encode;
        using (DocumentViewModel document = DocumentViewModel.Build(b => b.WithSize(size.X, size.Y)
                   .WithGraph(g =>
                   {
                       g.WithImageLayerNode("Art", art, ColorSpace.CreateSrgb(), out int id);
                       g.WithOutputNode(id, RenderNode.OutputPropertyName);
                   })))
        {
            Dispatcher.UIThread.RunJobs();
            Assert.True(TimelapseRecorder.TryCaptureArtwork(document, out encode, out VecI captured));
            Assert.Equal(size, captured);
        }

        int encodedOn = 0;
        byte[] png = [];
        Thread worker = new(() =>
        {
            encodedOn = Environment.CurrentManagedThreadId;
            png = encode!();
        });
        worker.Start();
        worker.Join();

        Assert.NotEqual(Environment.CurrentManagedThreadId, encodedOn);
        using Image image = Image.FromEncodedData(png)!;
        Assert.Equal(size, image.Size);

        // Drawn onto a default surface because reading a pixel assumes its float format.
        using Surface decoded = new(size);
        decoded.DrawingSurface.Canvas.DrawImage(image, 0, 0);
        Assert.Equal(Orange, decoded.GetSrgbPixel(new VecI(8, 8)));
    }
}
