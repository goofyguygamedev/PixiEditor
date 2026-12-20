using System.Collections.Generic;
using ChunkyImageLib;
using ChunkyImageLib.DataHolders;
using Drawie.Backend.Core;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Backend.Core.Surfaces;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Numerics;
using PixiEditor.Tests;
using Xunit;

namespace ChunkyImageLibTest;

public class ChunkyImageTests : PixiEditorTest
{
    [Fact]
    public void Dispose_ComplexImage_ReturnsAllChunks()
    {
        ChunkyImage image = new ChunkyImage(new VecI(ChunkyImage.FullChunkSize, ChunkyImage.FullChunkSize));
        image.EnqueueDrawRectangle(new(new(5, 5), new(80, 80), 0, 0, 2, Colors.AliceBlue, Colors.Snow));
        using (Chunk target = Chunk.Create(ColorSpace.CreateSrgb()))
        {
            image.DrawMostUpToDateChunkOn(new(0, 0), ChunkResolution.Full, target.Surface.DrawingSurface.Canvas, VecI.Zero);
            image.CancelChanges();
            image.EnqueueResize(new(ChunkyImage.FullChunkSize * 4, ChunkyImage.FullChunkSize * 4));
            image.EnqueueDrawRectangle(new(VecD.Zero, image.CommittedSize, 0, 0, 2, Colors.AliceBlue, Colors.Snow,
                BlendMode.Multiply));
            image.CommitChanges();
            image.SetBlendMode(BlendMode.Overlay);
            image.EnqueueDrawRectangle(new(VecD.Zero, image.CommittedSize, 0, 0, 2, Colors.AliceBlue, Colors.Snow,
                BlendMode.Multiply));
            image.EnqueueDrawRectangle(new(VecD.Zero, image.CommittedSize, 0, 0, 2, Colors.AliceBlue, Colors.Snow));
            image.CommitChanges();
            image.SetBlendMode(BlendMode.Screen);
            image.EnqueueDrawRectangle(new(VecD.Zero, image.CommittedSize, 0, 0, 2, Colors.AliceBlue, Colors.Snow));
            image.CancelChanges();
            image.SetBlendMode(BlendMode.SrcOver);
            image.EnqueueDrawRectangle(new(VecD.Zero, image.CommittedSize, 0, 0, 2, Colors.AliceBlue, Colors.Snow));
        }

        image.Dispose();

        Assert.Equal(0, Chunk.ChunkCounter);
    }

    [Fact]
    public void GetCommittedPixel_RedImage_ReturnsRedPixel()
    {
        const int chunkSize = ChunkyImage.FullChunkSize;
        ChunkyImage image = new ChunkyImage(new VecI(chunkSize * 2));
        image.EnqueueDrawRectangle
            (new ShapeData(new VecD(chunkSize), new VecD(chunkSize * 2), 0, 0, 0, Colors.Transparent, Colors.Red));
        image.CommitChanges();
        Assert.Equal(Colors.Red, image.GetCommittedPixel(new VecI(chunkSize + chunkSize / 2)));
        image.Dispose();
        Assert.Equal(0, Chunk.ChunkCounter);
    }

    [Fact]
    public void GetMostUpToDatePixel_BlendModeSrc_ReturnsCorrectPixel()
    {
        const int chunkSize = ChunkyImage.FullChunkSize;
        ChunkyImage image = new ChunkyImage(new VecI(chunkSize * 2));
        image.EnqueueDrawRectangle
            (new ShapeData(new VecD(chunkSize), new VecD(chunkSize * 2), 0, 0, 0, Colors.Transparent, Colors.Red));
        Assert.Equal(Colors.Red, image.GetMostUpToDatePixel(new VecI(chunkSize + chunkSize / 2)));
        image.Dispose();
        Assert.Equal(0, Chunk.ChunkCounter);
    }

    [Fact]
    public void GetMostUpToDatePixel_BlendModeSrcOver_ReturnsCorrectPixel()
    {
        const int chunkSize = ChunkyImage.FullChunkSize;
        ChunkyImage image = new ChunkyImage(new VecI(chunkSize * 2));
        image.EnqueueDrawRectangle
            (new ShapeData(new VecD(chunkSize), new VecD(chunkSize * 2), 0, 0, 0, Colors.Transparent, Colors.Red));
        image.CommitChanges();
        image.SetBlendMode(BlendMode.SrcOver);
        image.EnqueueDrawRectangle(new ShapeData(
            new VecD(chunkSize),
            new VecD(chunkSize * 2),
            0, 0,
            0,
            Colors.Transparent,
            new Color(0, 255, 0, 128)));
        Assert.Equal(new Color(127, 128, 0), image.GetMostUpToDatePixel(new VecI(chunkSize + chunkSize / 2)));
        image.Dispose();
        Assert.Equal(0, Chunk.ChunkCounter);
    }

    [Fact]
    public void Commit_AfterLaterOperationsSkippedADrawnChunk_KeepsBothChunks()
    {
        // A chunk picks up the queue where it left off, so one that later dabs miss still has to say
        // it is up to date: committing throws on a chunk it takes to be half processed.
        const int chunkSize = ChunkyImage.FullChunkSize;
        VecI first = new(chunkSize / 2);
        VecI second = new(chunkSize + (chunkSize / 2), chunkSize / 2);
        using ChunkyImage image = new(new VecI(chunkSize * 2, chunkSize));
        image.SetBlendMode(BlendMode.SrcOver);

        void Dab(VecI at) => image.EnqueueDrawRectangle(new ShapeData(
            at, new VecD(20), 0, 0, 0, Colors.Transparent, new Color(255, 0, 0, 128)));

        Dab(first);
        byte once = image.GetMostUpToDatePixel(first).A;
        Dab(second);
        Assert.Equal(once, image.GetMostUpToDatePixel(first).A);
        Assert.Equal(once, image.GetMostUpToDatePixel(second).A);
        Dab(first);
        byte twice = image.GetMostUpToDatePixel(first).A;
        Assert.True(twice > once);
        Dab(second);
        image.CommitChanges();

        Assert.Equal(twice, image.GetCommittedPixel(first).A);
        Assert.Equal(twice, image.GetCommittedPixel(second).A);
    }

    [Theory]
    [InlineData(BlendMode.Src, 1f, false)]
    [InlineData(BlendMode.SrcOver, 1f, false)]
    [InlineData(BlendMode.SrcOver, 0.5f, false)]
    [InlineData(BlendMode.Multiply, 1f, false)]
    [InlineData(BlendMode.DstOut, 1f, false)]
    [InlineData(BlendMode.SrcOver, 1f, true)]
    public void DrawMostUpToDateRegionOnEmpty_MatchesDrawMostUpToDateRegionOn(BlendMode mode, float opacity,
        bool lockTransparency)
    {
        // A brush that samples the canvas takes this shortcut for every dab. The region covers a chunk
        // with both old and new paint, one with only old, one with only new and an empty one, and its
        // edges fall inside them.
        const int chunk = ChunkyImage.FullChunkSize;
        using ChunkyImage image = new(new VecI(chunk * 2));

        void Rect(VecI at, Color color) =>
            image.EnqueueDrawRectangle(new ShapeData(at, new VecD(60), 0, 0, 0, Colors.Transparent, color));

        Rect(new VecI(chunk - 40, chunk - 40), new Color(200, 100, 50, 180));
        Rect(new VecI(chunk + 35, chunk - 40), new Color(20, 100, 250, 255));
        image.CommitChanges();

        image.SetBlendMode(mode);
        image.SetOpacity(opacity);
        if (lockTransparency)
        {
            image.EnableLockTransparency();
        }

        Rect(new VecI(chunk - 35, chunk - 35), new Color(0, 255, 0, 120));
        Rect(new VecI(chunk - 40, chunk + 35), new Color(255, 0, 255, 90));

        RectI region = new(chunk - 70, chunk - 70, 140, 140);
        using Texture expected = Texture.ForProcessing(region.Size, image.ProcessingColorSpace);
        using Texture actual = Texture.ForProcessing(region.Size, image.ProcessingColorSpace);
        image.DrawMostUpToDateRegionOn((RectD)region, ChunkResolution.Full, expected.DrawingSurface.Canvas, VecD.Zero);
        image.DrawMostUpToDateRegionOnEmpty(region, actual);

        bool anything = false;
        for (int y = 0; y < region.Height; y += 5)
        {
            for (int x = 0; x < region.Width; x += 5)
            {
                Color want = expected.GetSrgbPixel(new VecI(x, y));
                anything |= want.A > 0;
                Assert.Equal(want, actual.GetSrgbPixel(new VecI(x, y)));
            }
        }

        Assert.True(anything);
    }

    [Fact]
    public void GetCacheHash_ChangesWithEveryQueuedOperation()
    {
        using ChunkyImage image = new(new VecI(ChunkyImage.FullChunkSize));
        HashSet<int> hashes = [image.GetCacheHash()];
        for (int i = 0; i < 5; i++)
        {
            image.EnqueueDrawRectangle(new ShapeData(
                new VecD(50), new VecD(20), 0, 0, 0, Colors.Transparent, Colors.Red));
            Assert.True(hashes.Add(image.GetCacheHash()));
            Assert.Equal(image.GetCacheHash(), image.GetCacheHash());
        }

        image.CommitChanges();
        Assert.True(hashes.Add(image.GetCacheHash()));
    }

    [Fact]
    public void EnqueueDrawRectangle_OutsideOfImage_PartsAreNotDrawn()
    {
        const int chunkSize = ChunkyImage.FullChunkSize;
        using ChunkyImage image = new(new VecI(chunkSize));
        image.EnqueueDrawRectangle(new ShapeData(
            VecD.Zero,
            new VecD(chunkSize * 10),
            0, 0,
            0,
            Colors.Transparent,
            Colors.Red));
        image.CommitChanges();
        Assert.Collection(
            image.FindAllChunks(),
            elem => Assert.Equal(VecI.Zero, elem));
    }
}