using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Numerics;
using PixiEditor.Models.Handlers;
using PixiEditor.ViewModels.Document;

namespace PixiEditor.Tests;

/// <summary>
/// Covers what deleting a layer does, and in particular that it deletes the layer.
/// </summary>
public class DeleteLayerTests : FullPixiEditorTest
{
    private const int Size = 16;

    private static DocumentViewModel WithOneLayer() =>
        DocumentViewModel.Build(b => b.WithSize(Size, Size)
            .WithGraph(g => g.WithImageLayerNode("layer", new VecI(Size), ColorSpace.CreateSrgb(), out int id)
                .WithOutputNode(id, "Output")));

    private static Guid OnlyLayer(DocumentViewModel document) =>
        document.StructureHelper.GetAllMembers().OfType<ILayerHandler>().First().Id;

    [AvaloniaFact]
    public void DeletingALayerDeletesTheLayer()
    {
        DocumentViewModel document = WithOneLayer();
        Guid layer = OnlyLayer(document);

        document.Operations.DeleteStructureMembers([layer]);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(document.StructureHelper.Find(layer));
    }

    /// <summary>
    /// The fault this guards. With a selection on the canvas the operation used to clear the
    /// selected pixels instead, so the Layers panel's delete button emptied the layer and left it
    /// sitting there - and an artist who had selected something, which is most of the time, could
    /// not delete a layer at all.
    /// </summary>
    [AvaloniaFact]
    public void ASelectionDoesNotTurnADeleteIntoAnErase()
    {
        DocumentViewModel document = WithOneLayer();
        Guid layer = OnlyLayer(document);

        document.Operations.SelectAll(null!);
        Dispatcher.UIThread.RunJobs();
        Assert.False(document.SelectionPathBindable.IsEmpty);

        document.Operations.DeleteStructureMembers([layer]);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(document.StructureHelper.Find(layer));
    }

    [AvaloniaFact]
    public void TheSingleMemberDeleteKeepsItsWordToo()
    {
        // Two places inside the operations delete a member as part of a larger job - turning a
        // layer into a nested document, and a line tool click that drew nothing - and both were
        // quietly left with the member still there whenever a selection happened to be active.
        DocumentViewModel document = WithOneLayer();
        Guid layer = OnlyLayer(document);

        document.Operations.SelectAll(null!);
        Dispatcher.UIThread.RunJobs();

        document.Operations.DeleteStructureMember(layer);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(document.StructureHelper.Find(layer));
    }
}
