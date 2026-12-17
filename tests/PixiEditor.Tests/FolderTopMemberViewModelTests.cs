using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Numerics;
using PixiEditor.Models.Handlers;
using PixiEditor.ChangeableDocument.Enums;
using PixiEditor.Models.Layers;
using PixiEditor.ViewModels.Document;

namespace PixiEditor.Tests;

/// <summary>
/// The folder top-member cases again, driven through the document view model the way the Layers
/// panel drives them, and checked against what the Layers panel shows.
/// </summary>
public class FolderTopMemberViewModelTests : FullPixiEditorTest
{
    private const int Size = 16;

    private static string Describe(DocumentViewModel document)
    {
        static void Walk(IEnumerable<IStructureMemberHandler> members, int depth, List<string> lines)
        {
            foreach (var member in members)
            {
                lines.Add(new string(' ', depth * 2) + member.NodeNameBindable);
                if (member is IFolderHandler folder)
                    Walk(folder.Children, depth + 1, lines);
            }
        }

        List<string> lines = new();
        Walk(document.NodeGraph.StructureTree.Members, 0, lines);
        return string.Join("\n", lines);
    }

    /// <summary>Below, then Folder holding Inner (bottom) and Top - built with the panel's own operations.</summary>
    private static (DocumentViewModel Document, Guid Folder, Guid Inner, Guid Top) Setup()
    {
        DocumentViewModel document = DocumentViewModel.Build(b => b.WithSize(Size, Size)
            .WithGraph(g => g.WithImageLayerNode("Below", new VecI(Size), ColorSpace.CreateSrgb(), out int id)
                .WithOutputNode(id, "Output")));
        Dispatcher.UIThread.RunJobs();

        var below = document.StructureHelper.GetAllMembers().First();
        document.SetSelectedMember(below);
        Guid folder = document.Operations.CreateStructureMember(StructureMemberType.Folder, "Folder")!.Value;
        Dispatcher.UIThread.RunJobs();

        document.SetSelectedMember(below);
        Guid inner = document.Operations.CreateStructureMember(StructureMemberType.ImageLayer, "Inner")!.Value;
        Dispatcher.UIThread.RunJobs();
        document.Operations.MoveStructureMember(inner, folder, StructureMemberPlacement.Inside);
        Dispatcher.UIThread.RunJobs();

        document.SetSelectedMember(document.StructureHelper.Find(inner)!);
        Guid top = document.Operations.CreateStructureMember(StructureMemberType.ImageLayer, "Top")!.Value;
        Dispatcher.UIThread.RunJobs();

        return (document, folder, inner, top);
    }

    [AvaloniaFact]
    public void SetupIsAFolderOverALayer()
    {
        var (document, _, _, _) = Setup();
        Assert.Equal("Folder\n  Top\n  Inner\nBelow", Describe(document));
    }

    [AvaloniaFact]
    public void DuplicatingTheTopLayerOfAFolderPutsTheCopyAboveItInTheFolder()
    {
        var (document, _, _, top) = Setup();

        document.SetSelectedMember(document.StructureHelper.Find(top)!);
        Guid copy = document.Operations.DuplicateMember(top)!.Value;
        Dispatcher.UIThread.RunJobs();
        document.StructureHelper.Find(copy)!.NodeNameBindable = "Copy";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Folder\n  Copy\n  Top\n  Inner\nBelow", Describe(document));
    }

    [AvaloniaFact]
    public void MergingDownTheTopLayerOfAFolderKeepsTheResultInTheFolder()
    {
        var (document, _, inner, top) = Setup();

        document.Operations.MergeStructureMembers([top, inner], inner);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Folder\n  Inner\nBelow", Describe(document));
    }
}
