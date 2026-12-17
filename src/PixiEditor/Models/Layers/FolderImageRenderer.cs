using ChunkyImageLib.DataHolders;
using Drawie.Backend.Core;
using Drawie.Backend.Core.Bridge;
using PixiEditor.ChangeableDocument.Changeables.Graph.Interfaces;
using PixiEditor.ChangeableDocument.Rendering;
using PixiEditor.ViewModels.Document;

namespace PixiEditor.Models.Layers;

/// <summary>
/// Flattens a folder into a single image and wraps it in a new document, leaving the folder itself
/// untouched - what a merge of everything inside it would produce, without doing the merge.
/// </summary>
internal static class FolderImageRenderer
{
    /// <summary>Returns null when <paramref name="folderId"/> is not a folder in the document.</summary>
    public static DocumentViewModel? Render(DocumentViewModel document, Guid folderId)
    {
        var readOnly = document.AccessInternalReadOnlyDocument();
        if (readOnly.FindMember(folderId) is not IReadOnlyFolderNode folder)
            return null;

        int frame = document.AnimationDataViewModel.ActiveFrameBindable;

        // The folder and everything nested in it, folders included, so nested folders keep their
        // own opacity, blend mode and mask. Hidden members stay in the set: the renderer works on
        // copies that keep their visibility, so a hidden layer simply draws nothing, exactly as on
        // the canvas.
        HashSet<Guid> members = new() { folder.Id };
        folder.Content.Connection?.Node.TraverseBackwards(node =>
        {
            if (node is IReadOnlyStructureNode member)
                members.Add(member.Id);
            return true;
        });

        // A hidden folder would render as nothing at all, which is not what anyone asking for its
        // image wants. Leaving the folder out still draws its contents - just without the folder's
        // own opacity, blend mode and mask, which are not in effect while it is hidden anyway.
        if (!folder.IsVisible.Value)
            members.Remove(folder.Id);

        using Surface image = new(readOnly.Size);

        DrawingBackendApi.Current.RenderingDispatcher.Invoke(() =>
        {
            using DocumentRenderer renderer = new(readOnly);
            renderer.RenderLayers(image.DrawingSurface, members, frame, ChunkResolution.Full, readOnly.Size,
                includeFilters: true);
        });

        string name = folder.MemberName;
        return DocumentViewModel.Build(builder => builder
            .WithSize(readOnly.Size)
            .WithGraph(graph => graph
                .WithImageLayerNode(name, image, document.ProcessingColorSpace, out int id)
                .WithOutputNode(id, "Output")));
    }
}
