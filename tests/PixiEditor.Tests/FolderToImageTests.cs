using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Drawie.Backend.Core;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Backend.Core.Surfaces.PaintImpl;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument.Changeables.Graph.Interfaces;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.ChangeableDocument.Enums;
using PixiEditor.Helpers;
using PixiEditor.Models.Handlers;
using PixiEditor.Models.Layers;
using PixiEditor.Parser.Graph;
using PixiEditor.ViewModels.Document;

namespace PixiEditor.Tests;

/// <summary>
/// Folder to Image: the folder flattened into a new document, hidden layers left out, the source
/// document left exactly as it was.
/// </summary>
public class FolderToImageTests : FullPixiEditorTest
{
    private const int Size = 16;
    private static readonly Color Green = new(0, 200, 0);
    private static readonly Color Orange = new(255, 128, 0);
    private static readonly Color Blue = new(0, 0, 255);

    private static readonly RectD BelowBlock = new(1, 1, 4, 4);
    private static readonly RectD HiddenBlock = new(9, 9, 4, 4);
    private static readonly RectD ShownBlock = new(1, 9, 4, 4);

    private static Surface BlockSurface(RectD block, Color color)
    {
        Surface surface = new(new VecI(Size));
        using Paint paint = new() { Color = color, BlendMode = Drawie.Backend.Core.Surfaces.BlendMode.Src };
        surface.DrawingSurface.Canvas.DrawRect(block, paint);
        return surface;
    }

    /// <summary>Below (outside), then Folder holding Shown over Hidden, with Hidden switched off.</summary>
    private static (DocumentViewModel Document, Guid Folder, Guid Hidden, Guid Shown) Setup()
    {
        DocumentViewModel document = DocumentViewModel.Build(b => b.WithSize(Size, Size)
            .WithGraph(g =>
            {
                g.WithImageLayerNode("Below", BlockSurface(BelowBlock, Green), ColorSpace.CreateSrgb(),
                    out int belowId);
                g.WithImageLayerNode("Hidden", BlockSurface(HiddenBlock, Orange), ColorSpace.CreateSrgb(),
                    out int hiddenId);
                g.WithImageLayerNode("Shown", BlockSurface(ShownBlock, Blue), ColorSpace.CreateSrgb(),
                    out int shownId);
                Connect(g, hiddenId, belowId);
                Connect(g, shownId, hiddenId);
                g.WithOutputNode(shownId, RenderNode.OutputPropertyName);
            }));
        Dispatcher.UIThread.RunJobs();

        IStructureMemberHandler Named(string name) =>
            document.StructureHelper.GetAllMembers().First(m => m.NodeNameBindable == name);

        document.SetSelectedMember(Named("Below"));
        Guid folder = document.Operations.CreateStructureMember(StructureMemberType.Folder, "Folder")!.Value;
        Dispatcher.UIThread.RunJobs();

        Guid hidden = Named("Hidden").Id, shown = Named("Shown").Id;
        document.Operations.MoveStructureMember(hidden, folder, StructureMemberPlacement.Inside);
        Dispatcher.UIThread.RunJobs();
        document.Operations.MoveStructureMember(shown, folder, StructureMemberPlacement.Inside);
        Dispatcher.UIThread.RunJobs();

        Named("Hidden").IsVisibleBindable = false;
        Dispatcher.UIThread.RunJobs();

        return (document, folder, hidden, shown);
    }

    private static void Connect(NodeGraphBuilder g, int upper, int lower) =>
        g.AllNodes[upper - 1].WithConnections(
        [
            new PropertyConnection
            {
                OutputNodeId = lower,
                OutputPropertyName = RenderNode.OutputPropertyName,
                InputPropertyName = "Background"
            }
        ]);

    private static Color[] OnlyLayerPixels(DocumentViewModel document)
    {
        Guid layer = document.StructureHelper.GetAllMembers().OfType<ILayerHandler>().Single().Id;
        var image = ((IReadOnlyImageNode)document.AccessInternalReadOnlyDocument().FindMemberOrThrow(layer))
            .GetLayerImageAtFrame(0);
        return Enumerable.Range(0, Size * Size)
            .Select(i => image.GetCommittedPixel(new VecI(i % Size, i / Size))).ToArray();
    }

    private static int CountIn(Color[] pixels, RectD block) =>
        Enumerable.Range(0, Size * Size)
            .Where(i => block.ContainsInclusive(new VecD(i % Size + 0.5, i / Size + 0.5)))
            .Count(i => pixels[i].A != 0);

    [AvaloniaFact]
    public void TheImageHoldsTheVisibleLayersOfTheFolderAndNothingElse()
    {
        var (document, folder, _, _) = Setup();

        DocumentViewModel? image = FolderImageRenderer.Render(document, folder);

        Assert.NotNull(image);
        Assert.Equal(new VecI(Size), image!.SizeBindable);
        Color[] pixels = OnlyLayerPixels(image);
        Assert.Equal(16, CountIn(pixels, ShownBlock));
        Assert.Equal(0, CountIn(pixels, HiddenBlock));
        Assert.Equal(0, CountIn(pixels, BelowBlock));
        Assert.Equal(16, pixels.Count(p => p.A != 0));
    }

    [AvaloniaFact]
    public void TheSourceDocumentIsLeftAsItWas()
    {
        var (document, folder, hidden, shown) = Setup();
        int membersBefore = document.StructureHelper.GetAllMembers().Count;

        FolderImageRenderer.Render(document, folder);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(membersBefore, document.StructureHelper.GetAllMembers().Count);
        Assert.False(document.StructureHelper.Find(hidden)!.IsVisibleBindable);
        Assert.True(document.StructureHelper.Find(shown)!.IsVisibleBindable);
        Assert.Contains(document.StructureHelper.Find(shown), ((IFolderHandler)document.StructureHelper.Find(folder)!).Children);
    }

    [AvaloniaFact]
    public void AHiddenFolderStillGivesItsVisibleLayers()
    {
        var (document, folder, _, _) = Setup();
        document.StructureHelper.Find(folder)!.IsVisibleBindable = false;
        Dispatcher.UIThread.RunJobs();

        Color[] pixels = OnlyLayerPixels(FolderImageRenderer.Render(document, folder)!);

        Assert.Equal(16, CountIn(pixels, ShownBlock));
        Assert.Equal(0, CountIn(pixels, HiddenBlock));
        Assert.Equal(0, CountIn(pixels, BelowBlock));
    }

    [AvaloniaFact]
    public void ALayerIsNotAFolder()
    {
        var (document, _, _, shown) = Setup();
        Assert.Null(FolderImageRenderer.Render(document, shown));
    }
}
