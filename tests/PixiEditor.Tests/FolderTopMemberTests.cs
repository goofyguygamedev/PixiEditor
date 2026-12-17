using Avalonia.Headless.XUnit;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument;
using PixiEditor.ChangeableDocument.Actions;
using PixiEditor.ChangeableDocument.Actions.Generated;
using PixiEditor.ChangeableDocument.Actions.Undo;
using PixiEditor.ChangeableDocument.Changeables.Graph.Interfaces;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.ChangeableDocument.Enums;

namespace PixiEditor.Tests;

/// <summary>
/// Duplicating or merging down the top layer inside a folder. The fault these guard: the folder has
/// two image inputs, Background (what is below the folder) and Content (what is inside it), and the
/// new layer was put into the first one, Background - so it landed outside the folder, below it.
/// </summary>
public class FolderTopMemberTests : FullPixiEditorTest
{
    private static void Run(DocumentChangeTracker tracker, params IAction[] actions) =>
        tracker.ProcessAll(actions.Select(action => (ActionSource.User, action)).ToList());

    /// <summary>Which node feeds the named image input of <paramref name="node"/>, if any.</summary>
    private static Guid? Feeding(DocumentChangeTracker tracker, Guid node, string input) =>
        tracker.Document.FindNode(node).GetInputProperty(input)?.Connection?.Node.Id;

    private static Guid? Content(DocumentChangeTracker tracker, Guid folder) => Feeding(tracker, folder, "Content");
    private static Guid? Background(DocumentChangeTracker tracker, Guid node) => Feeding(tracker, node, "Background");

    /// <summary>
    /// Below (outside, under the folder), then Folder containing Inner (bottom) and Top.
    /// </summary>
    private static (DocumentChangeTracker Tracker, Guid Below, Guid Folder, Guid Inner, Guid Top) FolderOverLayer()
    {
        DocumentChangeTracker tracker = new();
        Guid output = Guid.NewGuid(), below = Guid.NewGuid(), folder = Guid.NewGuid(),
            inner = Guid.NewGuid(), top = Guid.NewGuid();
        Run(tracker,
            new CreateNode_Action(typeof(OutputNode), output, Guid.Empty),
            new ResizeCanvas_Action(new VecI(16), ResizeAnchor.TopLeft),
            new CreateStructureMember_Action(output, below, typeof(ImageLayerNode), Guid.Empty),
            new CreateStructureMember_Action(output, folder, typeof(FolderNode), Guid.Empty),
            new CreateStructureMember_Action(output, inner, typeof(ImageLayerNode), Guid.Empty),
            new MoveStructureMember_Action(inner, folder, true),
            new CreateStructureMember_Action(output, top, typeof(ImageLayerNode), Guid.Empty),
            new MoveStructureMember_Action(top, folder, true),
            new ChangeBoundary_Action());

        // Sanity: the setup is what the tests think it is.
        Assert.Equal(top, Content(tracker, folder));
        Assert.Equal(inner, Background(tracker, top));
        Assert.Equal(below, Background(tracker, folder));
        return (tracker, below, folder, inner, top);
    }

    [AvaloniaFact]
    public void DuplicatingTheTopLayerOfAFolderKeepsTheCopyInsideTheFolderAboveTheOriginal()
    {
        var (tracker, below, folder, _, top) = FolderOverLayer();
        using (tracker)
        {
            Guid copy = Guid.NewGuid();
            Run(tracker, new DuplicateLayer_Action(top, copy), new ChangeBoundary_Action());

            Assert.Equal(copy, Content(tracker, folder));
            Assert.Equal(top, Background(tracker, copy));
            Assert.Equal(below, Background(tracker, folder));

            Run(tracker, new Undo_Action());
            Assert.Null(tracker.Document.FindMember(copy));
            Assert.Equal(top, Content(tracker, folder));
            Assert.Equal(below, Background(tracker, folder));
        }
    }

    [AvaloniaFact]
    public void DuplicatingAFolderAtTheTopOfAFolderKeepsTheCopyInside()
    {
        var (tracker, _, folder, _, top) = FolderOverLayer();
        using (tracker)
        {
            Guid nested = Guid.NewGuid(), copy = Guid.NewGuid();
            Run(tracker,
                new CreateStructureMember_Action(folder, nested, typeof(FolderNode), top),
                new ChangeBoundary_Action());
            Assert.Equal(nested, Content(tracker, folder));

            Run(tracker, new DuplicateFolder_Action(nested, copy, null), new ChangeBoundary_Action());

            Assert.Equal(copy, Content(tracker, folder));
            Assert.Equal(nested, Background(tracker, copy));
        }
    }

    /// <summary>
    /// What DocumentOperationsModule.MergeStructureMembers queues for Merge Down of the top layer in
    /// a folder: the result is created above the top member, in the folder.
    /// </summary>
    [AvaloniaFact]
    public void MergingDownTheTopLayerOfAFolderKeepsTheResultInsideTheFolder()
    {
        var (tracker, below, folder, inner, top) = FolderOverLayer();
        using (tracker)
        {
            Guid merged = Guid.NewGuid();
            Run(tracker,
                new CreateStructureMember_Action(folder, merged, typeof(ImageLayerNode), top),
                new CombineStructureMembersOnto_Action(new HashSet<Guid> { top, inner }, merged),
                new DeleteStructureMember_Action(top),
                new DeleteStructureMember_Action(inner),
                new ChangeBoundary_Action());

            Assert.Equal(merged, Content(tracker, folder));
            Assert.Null(Background(tracker, merged));
            Assert.Equal(below, Background(tracker, folder));

            Run(tracker, new Undo_Action());
            Assert.Null(tracker.Document.FindMember(merged));
            Assert.Equal(top, Content(tracker, folder));
            Assert.Equal(inner, Background(tracker, top));
            Assert.Equal(below, Background(tracker, folder));
        }
    }

    [AvaloniaFact]
    public void ANewLayerAboveTheTopLayerOfAFolderGoesInsideTheFolder()
    {
        var (tracker, below, folder, _, top) = FolderOverLayer();
        using (tracker)
        {
            Guid added = Guid.NewGuid();
            Run(tracker,
                new CreateStructureMember_Action(folder, added, typeof(ImageLayerNode), top),
                new ChangeBoundary_Action());

            Assert.Equal(added, Content(tracker, folder));
            Assert.Equal(below, Background(tracker, folder));

            Run(tracker, new Undo_Action());
            Assert.Equal(top, Content(tracker, folder));
            Assert.Equal(below, Background(tracker, folder));
        }
    }
}
