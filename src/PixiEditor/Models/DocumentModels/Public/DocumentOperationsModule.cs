using PixiEditor.Helpers;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes.FilterNodes;
using PixiEditor.ChangeableDocument.Changeables.Graph.Palettes;
﻿using System.Collections.Immutable;
using PixiEditor.ChangeableDocument;
using PixiEditor.ChangeableDocument.Actions;
using PixiEditor.Helpers.Extensions;
using PixiEditor.ChangeableDocument.Actions.Generated;
using PixiEditor.ChangeableDocument.Helpers;
using PixiEditor.ChangeableDocument.Actions.Undo;
using PixiEditor.ChangeableDocument.Changeables.Graph.Nodes;
using PixiEditor.ChangeableDocument.Enums;
using Drawie.Backend.Core;
using Drawie.Backend.Core.ColorsImpl;
using Drawie.Backend.Core.Numerics;
using Drawie.Backend.Core.Surfaces.ImageData;
using Drawie.Backend.Core.Vector;
using PixiEditor.Extensions.CommonApi.Palettes;
using PixiEditor.Models.Clipboard;
using PixiEditor.Models.DocumentModels.UpdateableChangeExecutors;
using PixiEditor.Models.DocumentModels.UpdateableChangeExecutors.Features;
using PixiEditor.Models.DocumentPassthroughActions;
using PixiEditor.Models.Handlers;
using PixiEditor.Models.Layers;
using PixiEditor.Models.Position;
using PixiEditor.Models.Tools;
using Drawie.Numerics;
using PixiEditor.ChangeableDocument.Changeables;
using PixiEditor.ChangeableDocument.Changeables.Graph.Interfaces;
using PixiEditor.ViewModels.Document;
using PixiEditor.ViewModels.Nodes;

namespace PixiEditor.Models.DocumentModels.Public;
#nullable enable
internal class DocumentOperationsModule : IDocumentOperations
{
    private IDocument Document { get; }
    private DocumentInternalParts Internals { get; }

    public DocumentOperationsModule(IDocument document, DocumentInternalParts internals)
    {
        Document = document;
        Internals = internals;
    }

    public ChangeBlock StartChangeBlock()
    {
        return new ChangeBlock(Internals.ActionAccumulator);
    }

    /// <summary>
    /// Creates a new selection with the size of the document
    /// </summary>
    public void SelectAll(string renderOutput)
    {
        Select(new RectI(VecI.Zero, Document.SizeBindable), null, SelectionMode.Add);
    }

    /// <summary>
    /// Creates a new selection with the size of the document
    /// </summary>
    public void Select(RectI rect, string renderOutput, SelectionMode mode = SelectionMode.New)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(
            new SelectRectangle_Action(rect, mode, renderOutput),
            new EndSelectRectangle_Action());
    }

    /// <summary>
    /// Clears the current selection
    /// </summary>
    /// <summary>
    /// Selects the shape of the last selection again, centred on <paramref name="at"/>.
    /// </summary>
    /// <remarks>
    /// The shape only, not where it was: this is for repeating a selection somewhere new, which is
    /// what a double tap of Alt over the canvas asks for. Works for a lasso or wand shape too,
    /// since the path is only moved.
    /// </remarks>
    public void RepeatLastSelectionShape(VecI at)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        if (Document.LastSelectionShape is not { IsEmpty: false } shape)
            return;

        RectD bounds = shape.TightBounds;

        if (bounds is not { Width: > 0, Height: > 0 })
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        VectorPath moved = new(shape);
        moved.Offset((VecD)SelectionRepeat.OffsetToCentreOn(bounds, at));

        Internals.ActionAccumulator.AddFinishedActions(new SetSelection_Action(moved));
    }

    public void ClearSelection()
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new ClearSelection_Action());
    }

    /// <summary>
    /// Deletes selected pixels
    /// </summary>
    /// <param name="frame"></param>
    /// <param name="clearSelection">Should the selection be cleared</param>
    /// <param name="lastTransformRect"></param>
    public void DeleteSelectedPixels(int frame, bool clearSelection = false, RectD? lastTransformRect = null)
    {
        var members = Document.SelectedMembers;
        if (Internals.ChangeController.IsBlockingChangeActive || members?.Count == 0)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        VectorPath? selection = Internals.Tracker.Document.Selection?.SelectionPath ?? null;

        if (selection == null || selection.IsEmpty)
        {
            selection = new VectorPath();
            if (lastTransformRect is not null)
            {
                selection.AddRect(lastTransformRect.Value);
            }
        }

        foreach (var memberGuid in members)
        {
            var member = Document.StructureHelper.FindNode<IStructureMemberHandler>(memberGuid);
            if (member is null)
                continue;

            bool drawOnMask = member is not ILayerHandler layer || layer.ShouldDrawOnMask;
            if (drawOnMask && !member.HasMaskBindable)
                return;

            if (member is not IRasterLayerHandler)
            {
                var bounds = member.TightBounds;
                if (bounds is null)
                    continue;

                using var rectPath = new VectorPath();
                rectPath.AddRect(new RectD(bounds.Value.Pos, bounds.Value.Size));

                using var opped = selection.Op(rectPath, VectorPathOp.Intersect);

                if (!opped.IsEmpty)
                {
                    // TODO: Cut vectors
                    Internals.ActionAccumulator.AddActions(new DeleteStructureMember_Action(member.Id));
                }
            }
            else
            {
                Internals.ActionAccumulator.AddActions(new ClearSelectedArea_Action(member.Id,
                    selection, drawOnMask, frame));
            }
        }

        if (clearSelection)
            Internals.ActionAccumulator.AddActions(new ClearSelection_Action());
        Internals.ActionAccumulator.AddFinishedActions();
    }

    /// <summary>
    /// Sets the opacity of the member with the guid <paramref name="memberGuid"/>
    /// </summary>
    /// <param name="memberGuid">The Guid of the member</param>
    /// <param name="value">A value between 0 and 1</param>
    public void SetMemberOpacity(Guid memberGuid, float value)
    {
        if (Internals.ChangeController.IsBlockingChangeActive || value is > 1 or < 0)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(
            new StructureMemberOpacity_Action(memberGuid, value),
            new EndStructureMemberOpacity_Action());
    }

    /// <summary>
    /// Adds a new viewport or updates a existing one
    /// </summary>
    public void AddOrUpdateViewport(ViewportInfo info) =>
        Internals.ActionAccumulator.AddActions(new RefreshViewport_PassthroughAction(info));

    /// <summary>
    /// Deletes the viewport with the <paramref name="viewportGuid"/>
    /// </summary>
    /// <param name="viewportGuid">The Guid of the viewport to remove</param>
    public void RemoveViewport(Guid viewportGuid) =>
        Internals.ActionAccumulator.AddActions(new RemoveViewport_PassthroughAction(viewportGuid));

    /// <summary>
    /// Delete the whole undo stack
    /// </summary>
    public void ClearUndo()
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddActions(new DeleteRecordedChanges_Action());
    }

    /// <summary>
    /// Pastes the <paramref name="images"/> as new layers
    /// </summary>
    /// <param name="images">The images to paste</param>
    public void PasteImagesAsLayers(List<DataImage> images, int frame, bool resizeCanvasIfNeeded = true)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        var changeBlock = Document.Operations.StartChangeBlock();

        if (resizeCanvasIfNeeded)
        {
            RectI maxSize = new RectI(VecI.Zero, Document.SizeBindable);
            foreach (var imageWithName in images)
            {
                maxSize = maxSize.Union(new RectI(imageWithName.Position, imageWithName.Image.Size));
            }

            if (maxSize.Size != Document.SizeBindable)
                Internals.ActionAccumulator.AddActions(new ResizeCanvas_Action(maxSize.Size, ResizeAnchor.TopLeft));
        }

        foreach (var imageWithName in images)
        {
            var layerGuid = Internals.StructureHelper.CreateNewStructureMember(StructureMemberType.ImageLayer,
                Path.GetFileName(imageWithName.Name));
            DrawImage(imageWithName.Image,
                new ShapeCorners(new RectD(imageWithName.Position, imageWithName.Image.Size)),
                layerGuid, true, false, frame, false);
        }

        changeBlock.Dispose();
    }

    /// <summary>
    /// Creates a new structure member of type <paramref name="type"/> with the name <paramref name="name"/>
    /// </summary>
    /// <param name="type">The type of the member</param>
    /// <param name="name">The name of the member</param>
    /// <returns>The Guid of the new structure member or null if there is already an active change</returns>
    public Guid? CreateStructureMember(StructureMemberType type, string? name = null, bool finish = true)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return null;

        Internals.ChangeController.TryStopActiveExecutor();

        return Internals.StructureHelper.CreateNewStructureMember(type, name, finish);
    }

    public Guid? CreateStructureMember(Type structureMemberType, ActionSource source, string? name = null)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return null;

        Internals.ChangeController.TryStopActiveExecutor();

        return Internals.StructureHelper.CreateNewStructureMember(structureMemberType, name, source);
    }

    public Guid? ForceCreateStructureMember(Type structureMemberType, ActionSource source, string? name = null)
    {
        Internals.ChangeController.TryStopActiveExecutor();
        return Internals.StructureHelper.CreateNewStructureMember(structureMemberType, name, source);
    }

    /// <summary>
    /// Duplicates the member with the <paramref name="guidValue"/>
    /// </summary>
    /// <param name="guidValue">The Guid of the member</param>
    public Guid? DuplicateMember(Guid guidValue)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return null;

        Internals.ChangeController.TryStopActiveExecutor();

        bool isFolder = Document.StructureHelper.Find(guidValue) is IFolderHandler;
        Guid newGuid = Guid.NewGuid();
        if (!isFolder)
        {
            Internals.ActionAccumulator.AddFinishedActions(
                new DuplicateLayer_Action(guidValue, newGuid),
                new CreateAnimationDataFromLayer_Action(newGuid));
        }
        else
        {
            Internals.ActionAccumulator.AddFinishedActions(
                new DuplicateFolder_Action(guidValue, newGuid, null),
                new SetSelectedMember_PassthroughAction(newGuid),
                new CreateAnimationDataFromFolder_Action(newGuid));
        }

        return newGuid;
    }

    public Guid? ImportMember(Guid layerId, IDocument sourceDocument)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return null;

        Internals.ChangeController.TryStopActiveExecutor();

        if (sourceDocument == this.Document)
        {
            return DuplicateMember(layerId);
        }

        if (!sourceDocument.StructureHelper.TryFindNode(layerId, out IStructureMemberHandler? member))
            return null;

        Guid newGuid = Guid.NewGuid();
        if (member is ILayerHandler layer)
        {
            Internals.ActionAccumulator.AddFinishedActions(
                new ImportLayer_Action(sourceDocument.ShareNode<IReadOnlyLayerNode>(layer.Id), newGuid),
                new CreateAnimationDataFromLayer_Action(newGuid));
        }
        else if (member is IFolderHandler folder)
        {
            Internals.ActionAccumulator.AddFinishedActions(
                new ImportFolder_Action(sourceDocument.ShareNode<IReadOnlyFolderNode>(folder.Id), newGuid, null),
                new SetSelectedMember_PassthroughAction(newGuid),
                new CreateAnimationDataFromFolder_Action(newGuid));
        }

        return newGuid;
    }

    public Guid? ImportNode(Guid nodeId, IDocument sourceDocument)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return null;

        Internals.ChangeController.TryStopActiveExecutor();

        if (sourceDocument == this.Document)
        {
            return DuplicateNode(nodeId);
        }

        if (!sourceDocument.StructureHelper.TryFindNode(nodeId, out INodeHandler? node))
            return null;

        Guid newGuid = Guid.NewGuid();
        if (node is ILayerHandler)
        {
            Internals.ActionAccumulator.AddFinishedActions(
                new ImportLayer_Action(sourceDocument.ShareNode<IReadOnlyLayerNode>(nodeId), newGuid),
                new CreateAnimationDataFromLayer_Action(newGuid));
        }
        else if (node is IFolderHandler)
        {
            Internals.ActionAccumulator.AddFinishedActions(
                new ImportFolder_Action(sourceDocument.ShareNode<IReadOnlyFolderNode>(nodeId), newGuid, null),
                new SetSelectedMember_PassthroughAction(newGuid));
        }
        else
        {
            Internals.ActionAccumulator.AddFinishedActions(
                new ImportNode_Action(sourceDocument.ShareNode<IReadOnlyNode>(nodeId), newGuid));
        }

        return newGuid;
    }

    /// <summary>
    /// Delete the member with the <paramref name="guidValue"/>
    /// </summary>
    /// <param name="guidValue">The Guid of the layer</param>
    /// <remarks>
    /// Deletes the member, selection or no selection. This used to clear the selected pixels
    /// instead whenever there was a selection, which made the Layers panel's own delete button
    /// leave the layer behind and empty it out - and did the same to the two places in here that
    /// delete a member as part of something else, so converting a layer to a nested document left
    /// the original, and a click of the line tool that drew nothing left the empty layer it had
    /// made. Delete means one thing or the other depending on where the key was pressed, which is
    /// a question for the command that was invoked: PixiEditor.Document.DeleteSelected asks it for
    /// the viewport, and that is the right place for it.
    /// </remarks>
    public void DeleteStructureMember(Guid guidValue)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new DeleteStructureMember_Action(guidValue));
    }

    /// <summary>
    /// Deletes all members with the <paramref name="guids"/>
    /// </summary>
    /// <param name="guids">The Guids of the layers to delete</param>
    /// <remarks>See <see cref="DeleteStructureMember"/>: a selection does not turn this into a
    /// pixel delete.</remarks>
    public void DeleteStructureMembers(IReadOnlyList<Guid> guids, bool selectNext = true)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Guid closestMember = Document.StructureHelper.FindClosestMember(guids);

        IAction[] actions = new IAction[guids.Count + (selectNext ? 1 : 0)];
        for (int i = 0; i < guids.Count; i++)
        {
            actions[i] = new DeleteStructureMember_Action(guids[i]);
        }

        if (selectNext)
        {
            if (closestMember != Guid.Empty)
            {
                actions[^1] = new SetSelectedMember_PassthroughAction(closestMember);
            }
        }

        Internals.ActionAccumulator.AddFinishedActions(actions);
    }

    /// <summary>
    /// Resizes the canvas (Does not upscale the content of the image)
    /// </summary>
    /// <param name="newSize">The size the canvas should be resized to</param>
    /// <param name="anchor">Where the existing content should be put</param>
    public void ResizeCanvas(VecI newSize, ResizeAnchor anchor)
    {
        if (Internals.ChangeController.IsBlockingChangeActive || newSize.X > Constants.MaxCanvasSize ||
            newSize.Y > Constants.MaxCanvasSize ||
            newSize.X < 1 ||
            newSize.Y < 1)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        if (Document.ReferenceLayerHandler.ReferenceTexture is not null)
        {
            VecI offset = anchor.FindOffsetFor(Document.SizeBindable, newSize);
            ShapeCorners curShape = Document.ReferenceLayerHandler.ReferenceShapeBindable;
            ShapeCorners offsetCorners = new ShapeCorners()
            {
                TopLeft = curShape.TopLeft + offset,
                TopRight = curShape.TopRight + offset,
                BottomLeft = curShape.BottomLeft + offset,
                BottomRight = curShape.BottomRight + offset,
            };
            Internals.ActionAccumulator.AddActions(new TransformReferenceLayer_Action(offsetCorners),
                new EndTransformReferenceLayer_Action());
        }

        Internals.ActionAccumulator.AddFinishedActions(new ResizeCanvas_Action(newSize, anchor));
    }

    /// <summary>
    /// Resizes the image (Upscales the content of the image)
    /// </summary>
    /// <param name="newSize">The size the image should be resized to</param>
    /// <param name="resampling">The resampling method to use</param>
    public void ResizeImage(VecI newSize, ResamplingMethod resampling)
    {
        if (Internals.ChangeController.IsBlockingChangeActive || newSize.X > 9999 || newSize.Y > 9999 ||
            newSize.X < 1 ||
            newSize.Y < 1)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        if (Document.ReferenceLayerHandler.ReferenceTexture is not null)
        {
            VecD scale = ((VecD)newSize).Divide(Document.SizeBindable);
            ShapeCorners curShape = Document.ReferenceLayerHandler.ReferenceShapeBindable;
            ShapeCorners offsetCorners = new ShapeCorners()
            {
                TopLeft = curShape.TopLeft.Multiply(scale),
                TopRight = curShape.TopRight.Multiply(scale),
                BottomLeft = curShape.BottomLeft.Multiply(scale),
                BottomRight = curShape.BottomRight.Multiply(scale),
            };
            Internals.ActionAccumulator.AddActions(new TransformReferenceLayer_Action(offsetCorners),
                new EndTransformReferenceLayer_Action());
        }

        Internals.ActionAccumulator.AddFinishedActions(new ResizeImage_Action(newSize, resampling));
    }

    /// <summary>
    /// Replaces all <paramref name="oldColor"/> with <paramref name="newColor"/>
    /// </summary>
    /// <param name="oldColor">The color to replace</param>
    /// <param name="newColor">The new color</param>
    public void ReplaceColor(PaletteColor oldColor, PaletteColor newColor, int frame)
    {
        if (Internals.ChangeController.IsBlockingChangeActive || oldColor == newColor)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new ReplaceColor_Action(oldColor.ToColor(), newColor.ToColor(),
            frame));
        ReplaceInPalette(oldColor, newColor);
    }

    private void ReplaceInPalette(PaletteColor oldColor, PaletteColor newColor)
    {
        int indexOfOldColor = Document.Palette.IndexOf(oldColor);
        if (indexOfOldColor == -1)
            return;

        Document.Palette.RemoveAt(indexOfOldColor);
        Document.Palette.Insert(indexOfOldColor, newColor);
    }

    /// <summary>
    /// Creates a new mask on the <paramref name="member"/>
    /// </summary>
    public void CreateMask(IStructureMemberHandler member)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        if (!member.MaskIsVisibleBindable)
            Internals.ActionAccumulator.AddActions(new StructureMemberMaskIsVisible_Action(true, member.Id));
        Internals.ActionAccumulator.AddFinishedActions(new CreateStructureMemberMask_Action(member.Id));
    }

    /// <summary>
    /// Deletes the mask of the <paramref name="member"/>
    /// </summary>
    public void DeleteMask(IStructureMemberHandler member)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new DeleteStructureMemberMask_Action(member.Id));
    }

    /// <summary>
    /// Applies the mask to the image
    /// </summary>
    public void ApplyMask(IStructureMemberHandler member, int frame)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new ApplyMask_Action(member.Id, frame),
            new DeleteStructureMemberMask_Action(member.Id));
    }

    /// <summary>
    /// Sets the selected structure memeber
    /// </summary>
    /// <param name="memberGuid">The Guid of the member to select</param>
    public void SetSelectedMember(Guid memberGuid) =>
        Internals.ActionAccumulator.AddActions(new SetSelectedMember_PassthroughAction(memberGuid));

    /// <summary>
    /// Adds a member to the soft selection
    /// </summary>
    /// <param name="memberGuid">The Guid of the member to add</param>
    public void AddSoftSelectedMember(Guid memberGuid) =>
        Internals.ActionAccumulator.AddActions(new AddSoftSelectedMember_PassthroughAction(memberGuid));

    /// <summary>
    /// Removes a member from the soft selection
    /// </summary>
    /// <param name="memberGuid">The Guid of the member to remove</param>
    public void RemoveSoftSelectedMember(Guid memberGuid) =>
        Internals.ActionAccumulator.AddActions(new RemoveSoftSelectedMember_PassthroughAction(memberGuid));

    /// <summary>
    /// Clears the soft selection
    /// </summary>
    public void ClearSoftSelectedMembers() =>
        Internals.ActionAccumulator.AddActions(new ClearSoftSelectedMembers_PassthroughAction());

    public void SetActiveFrame(int newFrame) =>
        Internals.ActionAccumulator.AddActions(new SetActiveFrame_PassthroughAction(newFrame));

    public void AddSelectedKeyFrame(Guid keyFrameGuid) =>
        Internals.ActionAccumulator.AddActions(new AddSelectedKeyFrame_PassthroughAction(keyFrameGuid));

    public void RemoveSelectedKeyFrame(Guid keyFrameGuid) =>
        Internals.ActionAccumulator.AddActions(new RemoveSelectedKeyFrame_PassthroughAction(keyFrameGuid));

    public void ClearSelectedKeyFrames() =>
        Internals.ActionAccumulator.AddActions(new ClearSelectedKeyFrames_PassthroughAction());

    /// <summary>
    /// Undo last change
    /// </summary>
    public void Undo()
    {
        IMidChangeUndoableExecutor executor =
            Internals.ChangeController.TryGetExecutorFeature<IMidChangeUndoableExecutor>();

        MergeProbe.Mark($"Undo pressed: midChangeExecutor={executor?.GetType().Name ?? "none"} " +
                        $"canUndo={executor?.CanUndo} blocking={Internals.ChangeController.IsBlockingChangeActive}");

        if (executor is { CanUndo: true })
        {
            MergeProbe.Write("undo", "routed to the tool's own undo stack, document history untouched");
            executor.OnMidChangeUndo();
            return;
        }

        if (Internals.ChangeController.IsBlockingChangeActive)
        {
            MergeProbe.Write("undo", "dropped: a blocking change is active");
            return;
        }

        Internals.ChangeController.TryStopActiveExecutor();
        Internals.ActionAccumulator.AddActions(new Undo_Action());
    }

    /// <summary>
    /// Redo previously undone change
    /// </summary>
    public void Redo()
    {
        IMidChangeUndoableExecutor executor =
            Internals.ChangeController.TryGetExecutorFeature<IMidChangeUndoableExecutor>();
        if (executor is { CanRedo: true })
        {
            executor.OnMidChangeRedo();
            return;
        }

        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        if (!Internals.ChangeController.IsChangeOfTypeActive<IMidChangeUndoableExecutor>())
        {
            Internals.ChangeController.TryStopActiveExecutor();
        }

        Internals.ActionAccumulator.AddActions(new Redo_Action());
    }

    public void NudgeSelectedObject(VecI distance)
    {
        if (Internals.ChangeController.IsChangeOfTypeActive<ITransformableExecutor>())
        {
            Internals.ChangeController.SelectedObjectNudgedInlet(distance);
        }
    }

    /// <summary>
    /// Moves a member next to or inside another structure member
    /// </summary>
    /// <param name="memberToMove">The member to move</param>
    /// <param name="memberToMoveIntoOrNextTo">The target member</param>
    /// <param name="placement">Where to place the <paramref name="memberToMove"/></param>
    public void MoveStructureMember(Guid memberToMove, Guid memberToMoveIntoOrNextTo,
        StructureMemberPlacement placement)
    {
        if (Internals.ChangeController.IsBlockingChangeActive || memberToMove == memberToMoveIntoOrNextTo)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.StructureHelper.TryMoveStructureMember(memberToMove, memberToMoveIntoOrNextTo, placement);
    }

    /// <summary>
    /// Merge all structure members with the Guids inside <paramref name="members"/>
    /// </summary>
    /// <summary>
    /// Collapses several members into one new layer in their place.
    /// </summary>
    /// <param name="members">The members to merge. Fewer than two does nothing.</param>
    /// <param name="keepNameOf">
    /// Whose name the merged layer takes. Merging into a layer should leave that layer's name on
    /// the result - merging "Layer 1" down into "Terrain" gives "Terrain", not "Layer 1" - so the
    /// caller names the one being merged into. Left out, the first member's name is used, which is
    /// all a merge of several layers at once can reasonably pick.
    /// </param>
    public void MergeStructureMembers(IReadOnlyList<Guid> members, Guid? keepNameOf = null)
    {
        MergeProbe.Mark($"MergeStructureMembers [{string.Join(", ", members.Select(MergeProbe.Short))}] " +
                        $"keepNameOf={(keepNameOf is null ? "none" : MergeProbe.Short(keepNameOf.Value))} " +
                        $"blocking={Internals.ChangeController.IsBlockingChangeActive} " +
                        $"activeExecutor={Internals.ChangeController.GetType().Name}");

        if (Internals.ChangeController.IsBlockingChangeActive || members.Count < 2)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        IStructureMemberHandler? node = Document.StructureHelper.FindNode<IStructureMemberHandler>(members[0]);

        if (node is null)
            return;

        INodeHandler? parent = null;
        // The member that feeds the parent: the merged layer goes right where it was. When that is
        // the top member of a folder the parent is the folder, and the layer has to go into its
        // Content - without this it went into the folder's Background, below and outside the folder.
        INodeHandler? topMember = null;

        node.TraverseForwards(traversedNode =>
        {
            if (!members.Contains(traversedNode.Id))
            {
                parent = traversedNode;
                return Traverse.Exit;
            }

            topMember = traversedNode;
            return Traverse.Further;
        });

        if (parent is null)
            return;

        Guid newGuid = Guid.NewGuid();

        IStructureMemberHandler? nameSource = keepNameOf is null
            ? node
            : Document.StructureHelper.FindNode<IStructureMemberHandler>(keepNameOf.Value) ?? node;

        Internals.ActionAccumulator.StartChangeBlock();

        //make a new layer, put combined image onto it, delete layers that were merged
        bool allVectorNodes = members.All(x => Document.StructureHelper.Find(x) is IVectorLayerHandler);
        Type layerToCreate = allVectorNodes ? typeof(VectorLayerNode) : typeof(ImageLayerNode);
        Internals.ActionAccumulator.AddActions(
            new CreateStructureMember_Action(parent.Id, newGuid, layerToCreate, topMember?.Id ?? Guid.Empty),
            new StructureMemberName_Action(newGuid, nameSource.NodeNameBindable),
            new CombineStructureMembersOnto_Action(members.ToHashSet(), newGuid));
        foreach (var member in members)
            Internals.ActionAccumulator.AddActions(new DeleteStructureMember_Action(member));

        // Without this the selection lands on whatever happens to sit next to the hole the merged
        // layers left, which is nearly always the layer below. The result of the merge is what the
        // artist is working on, so that is what stays selected.
        Internals.ActionAccumulator.AddActions(
            new ClearSoftSelectedMembers_PassthroughAction(),
            new SetSelectedMember_PassthroughAction(newGuid));

        Internals.ActionAccumulator.EndChangeBlock();
    }

    /// <summary>
    /// Starts a image transform and pastes the transformed image on the currently selected layer
    /// </summary>
    /// <param name="image">The image to paste</param>
    /// <param name="startPos">Where the transform should start</param>
    public void PasteImageWithTransform(Surface image, VecI startPos)
    {
        if (Document.SelectedStructureMember is null || Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStartExecutor(new PasteImageExecutor(image, startPos));
    }

    /// <summary>
    /// Starts a image transform and pastes the transformed image on the currently selected layer
    /// </summary>
    /// <param name="image">The image to paste</param>
    /// <param name="startPos">Where the transform should start</param>
    public void PasteImageWithTransform(Surface image, VecI startPos, Guid memberGuid, bool drawOnMask)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ChangeController.TryStartExecutor(new PasteImageExecutor(image, startPos, memberGuid, drawOnMask));
    }

    /// <summary>
    /// Starts a transform on the selected area
    /// </summary>
    /// <param name="toolLinked">Is this transform started by a tool</param>
    /// <param name="moveAllLayers">
    /// Start with the scope holding Alt would have given: every raster layer the selection
    /// crosses, rather than the layers picked in the panel.
    /// </param>
    public void TransformSelectedArea(bool toolLinked, bool moveAllLayers = false)
    {
        if (Internals.ChangeController.IsBlockingChangeActive && !toolLinked)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ChangeController.TryStartExecutor(new TransformSelectedExecutor(toolLinked, moveAllLayers));
    }

    /// <summary>
    /// Ties stopping the currently executing tool linked executor
    /// </summary>
    public void TryStopToolLinkedExecutor()
    {
        if (Internals.ChangeController.GetCurrentExecutorType() == ExecutorType.ToolLinked)
            Internals.ChangeController.TryStopActiveExecutor();
    }

    public void DrawImage(Surface image, ShapeCorners corners, Guid memberGuid, bool ignoreClipSymmetriesEtc,
        bool drawOnMask, int frame) =>
        DrawImage(image, corners, memberGuid, ignoreClipSymmetriesEtc, drawOnMask, frame, true);

    /// <summary>
    /// Draws a image on the member with the <paramref name="memberGuid"/>
    /// </summary>
    /// <param name="image">The image to draw onto the layer</param>
    /// <param name="corners">The shape the image should fit into</param>
    /// <param name="memberGuid">The Guid of the member to paste on</param>
    /// <param name="ignoreClipSymmetriesEtc">Ignore selection clipping and symmetry (See DrawingChangeHelper.ApplyClipsSymmetriesEtc of UpdateableDocument)</param>
    /// <param name="drawOnMask">Draw on the mask or on the image</param>
    /// <param name="finish">Is this a finished action</param>
    private void DrawImage(Surface image, ShapeCorners corners, Guid memberGuid, bool ignoreClipSymmetriesEtc,
        bool drawOnMask, int atFrame, bool finish)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddActions(
            new PasteImage_Action(image, corners, memberGuid, ignoreClipSymmetriesEtc, drawOnMask, atFrame, default),
            new EndPasteImage_Action());
        if (finish)
            Internals.ActionAccumulator.AddFinishedActions();
    }

    /// <summary>
    /// Resizes the canvas to fit the content
    /// </summary>
    public void ClipCanvas()
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(
            new ClipCanvas_Action(Document.AnimationHandler.ActiveFrameBindable));
    }

    /// <summary>
    /// Flips the image on the <paramref name="flipType"/> axis
    /// </summary>
    public void FlipImage(FlipType flipType, int frame) => FlipImage(flipType, null, frame);

    /// <summary>
    /// Flips the members with the Guids of <paramref name="membersToFlip"/> on the <paramref name="flipType"/> axis
    /// </summary>
    public void FlipImage(FlipType flipType, List<Guid> membersToFlip, int frame)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new FlipImage_Action(flipType, frame, membersToFlip));
    }

    /// <summary>
    /// Rotates the image
    /// </summary>
    /// <param name="rotation">The degrees to rotate the image by</param>
    public void RotateImage(RotationAngle rotation) => RotateImage(rotation, null, -1);

    /// <summary>
    /// Rotates the members with the Guids of <paramref name="membersToRotate"/>
    /// </summary>
    /// <param name="rotation">The degrees to rotate the members by</param>
    public void RotateImage(RotationAngle rotation, List<Guid> membersToRotate, int frame)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new RotateImage_Action(rotation, membersToRotate, frame));
    }

    /// <summary>
    /// Puts the content of the image in the middle of the canvas
    /// </summary>
    public void CenterContent(IReadOnlyList<Guid> structureMembers, int frame)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new CenterContent_Action(structureMembers.ToList(), frame));
    }

    /// <summary>
    /// Imports a reference layer from a Pbgra Int32 array
    /// </summary>
    /// <param name="imageSize">The size of the image</param>
    public void ImportReferenceLayer(ImmutableArray<byte> imageBgra8888Bytes, VecI imageSize)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        RectD referenceImageRect =
            new RectD(VecD.Zero, Document.SizeBindable).AspectFit(new RectD(VecD.Zero, imageSize));
        ShapeCorners corners = new ShapeCorners(referenceImageRect);
        Internals.ActionAccumulator.AddFinishedActions(new SetReferenceLayer_Action(corners, imageBgra8888Bytes,
            imageSize));
    }

    /// <summary>
    /// Deletes the reference layer
    /// </summary>
    public void DeleteReferenceLayer()
    {
        if (Internals.ChangeController.IsBlockingChangeActive ||
            Document.ReferenceLayerHandler.ReferenceTexture is null)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new DeleteReferenceLayer_Action());
    }

    /// <summary>
    /// Starts a transform on the reference layer
    /// </summary>
    public void TransformReferenceLayer()
    {
        if (Document.ReferenceLayerHandler.ReferenceTexture is null ||
            Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ChangeController.TryStartExecutor(new TransformReferenceLayerExecutor());
    }

    /// <summary>
    /// Resets the reference layer transform
    /// </summary>
    public void ResetReferenceLayerPosition()
    {
        if (Document.ReferenceLayerHandler.ReferenceTexture is null ||
            Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        VecD size = new(Document.ReferenceLayerHandler.ReferenceTexture.Size.X,
            Document.ReferenceLayerHandler.ReferenceTexture.Size.Y);
        RectD referenceImageRect = new RectD(VecD.Zero, Document.SizeBindable).AspectFit(new RectD(VecD.Zero, size));
        ShapeCorners corners = new ShapeCorners(referenceImageRect);
        Internals.ActionAccumulator.AddFinishedActions(
            new TransformReferenceLayer_Action(corners),
            new EndTransformReferenceLayer_Action()
        );
    }

    public void SelectionToMask(SelectionMode mode, int frame)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        if (Document.SelectedStructureMember is not { } member || Document.SelectionPathBindable.IsEmpty)
            return;

        if (!Document.SelectedStructureMember.HasMaskBindable)
        {
            Internals.ActionAccumulator.AddActions(new CreateStructureMemberMask_Action(member.Id));
        }

        Internals.ActionAccumulator.AddFinishedActions(new SelectionToMask_Action(member.Id, mode, frame));
    }

    public void CropToSelection(int frame, bool clearSelection = true)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        var bounds = Document.SelectionPathBindable.TightBounds;
        if (Document.SelectionPathBindable.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0)
            return;

        Internals.ActionAccumulator.AddActions(new Crop_Action((RectI)bounds));

        if (clearSelection)
        {
            Internals.ActionAccumulator.AddFinishedActions(new ClearSelection_Action());
        }
        else
        {
            Internals.ActionAccumulator.AddFinishedActions();
        }
    }

    public void ModifySelection(SelectionModification modification, int amount)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();
        Internals.ActionAccumulator.AddFinishedActions(new ModifySelection_Action(modification, amount));
    }

    public void OffsetCanvasWrapped(VecI offset, int frame)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();
        Internals.ActionAccumulator.AddFinishedActions(new OffsetCanvasWrapped_Action(offset, frame));
    }

    public void ReduceToPalette(Guid member, Palette palette, DitherMode mode, int frame)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();
        Internals.ActionAccumulator.AddFinishedActions(new ReduceToPalette_Action(member, palette, mode, frame));
    }

    /// <summary>
    /// Adds a filter to the end of a layer's filter chain, so it affects that layer alone and stays
    /// editable in the node graph.
    /// </summary>
    /// <summary>
    /// Starts a live colour correction on a layer, or re-tunes the one already running, so a window
    /// of sliders can be dragged against the canvas. Only the selection is touched when there is
    /// one. Nothing is committed until <see cref="EndAdjustColors"/>.
    /// </summary>
    public void AdjustColors(IStructureMemberHandler member, ColorAdjustments adjustments)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        bool drawOnMask = member is not ILayerHandler layer || layer.ShouldDrawOnMask;

        Internals.ActionAccumulator.AddActions(new AdjustColors_Action(member.Id, adjustments, drawOnMask,
            Document.AnimationHandler.ActiveFrameBindable));
    }

    /// <summary>Keeps the live colour correction as one undo step, or throws it away.</summary>
    public void EndAdjustColors(bool keep)
    {
        Internals.ActionAccumulator.AddFinishedActions(new EndAdjustColors_Action());

        if (!keep)
        {
            Internals.ActionAccumulator.AddFinishedActions(new Undo_Action());
        }
    }

    /// <summary>
    /// Runs a layer effect into the member's own pixels, re-tuning the live one if there already is
    /// one. Nothing is committed until <see cref="EndLayerEffect"/>.
    /// </summary>
    public void ApplyLayerEffect(IStructureMemberHandler member, LayerEffectSettings settings)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        bool drawOnMask = member is not ILayerHandler layer || layer.ShouldDrawOnMask;

        Internals.ActionAccumulator.AddActions(new ApplyLayerEffect_Action(member.Id, settings, drawOnMask,
            Document.AnimationHandler.ActiveFrameBindable));
    }

    /// <summary>Keeps the live effect as one undo step, or throws it away.</summary>
    public void EndLayerEffect(bool keep)
    {
        Internals.ActionAccumulator.AddFinishedActions(new EndApplyLayerEffect_Action());

        if (!keep)
        {
            Internals.ActionAccumulator.AddFinishedActions(new Undo_Action());
        }
    }

    public void AddLayerFilter(Type filterNodeType, IStructureMemberHandler member)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Guid id = Guid.NewGuid();
        List<IAction> actions = [new CreateNode_Action(filterNodeType, id, Guid.Empty)];

        if (member.InputPropertyMap[StructureNode.FiltersPropertyName].ConnectedOutput is { } previous)
        {
            actions.Add(new ConnectProperties_Action(id, previous.Node.Id, FilterNode.InputPropertyName, previous.PropertyName));
        }

        actions.Add(new ConnectProperties_Action(member.Id, id, StructureNode.FiltersPropertyName, FilterNode.OutputPropertyName));
        actions.Add(new NodePosition_Action([id], member.PositionBindable + new VecD(-260, 120)));
        actions.Add(new EndNodePosition_Action());

        Internals.ActionAccumulator.AddFinishedActions(actions.ToArray());
    }

    /// <summary>Adds an effect over the whole image, just before the graph's output.</summary>
    public void AddImageEffect(Type effectNodeType)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        INodeHandler output = Document.NodeGraphHandler.OutputNode;
        Guid id = Guid.NewGuid();
        List<IAction> actions = [new CreateNode_Action(effectNodeType, id, Guid.Empty)];

        if (output.InputPropertyMap[OutputNode.InputPropertyName].ConnectedOutput is { } previous)
        {
            actions.Add(new ConnectProperties_Action(id, previous.Node.Id, "Background", previous.PropertyName));
        }

        actions.Add(new ConnectProperties_Action(output.Id, id, OutputNode.InputPropertyName, "Output"));
        actions.Add(new NodePosition_Action([id], output.PositionBindable + new VecD(-260, 0)));
        actions.Add(new EndNodePosition_Action());

        Internals.ActionAccumulator.AddFinishedActions(actions.ToArray());
    }

    public void FlattenImage()
    {
        List<Guid> members = Document.NodeGraphHandler.AllNodes
            .OfType<IStructureMemberHandler>()
            .Select(member => member.Id)
            .ToList();

        MergeStructureMembers(members);
    }

    public void InvertSelection()
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        var selection = Document.SelectionPathBindable;
        var inverse = new VectorPath();
        inverse.AddRect(new RectD(new(0, 0), Document.SizeBindable));

        Internals.ActionAccumulator.AddFinishedActions(
            new SetSelection_Action(inverse.Op(selection, VectorPathOp.Difference)));
    }

    public Guid? Rasterize(Guid memberId, ActionSource source = ActionSource.User)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return null;

        Internals.ChangeController.TryStopActiveExecutor();

        Guid newGuid = Guid.NewGuid();
        if (source == ActionSource.Automated)
        {
            Internals.ActionAccumulator.AddActions(source,
                new RasterizeMember_Action(memberId, newGuid, Document.AnimationHandler.ActiveFrameBindable));
        }
        else
        {
            Internals.ActionAccumulator.AddFinishedActions(new RasterizeMember_Action(memberId,
                newGuid,
                Document.AnimationHandler.ActiveFrameBindable));
        }

        return newGuid;
    }

    public void InvokeCustomAction(Action action, bool stopActiveExecutor = true)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        if (stopActiveExecutor)
        {
            Internals.ChangeController.TryStopActiveExecutor();
        }

        IAction targetAction = new InvokeAction_PassthroughAction(action);

        Internals.ActionAccumulator.AddActions(targetAction);
    }

    public void UseLinearSrgbProcessing()
    {
        Internals.ActionAccumulator.AddFinishedActions(
            new ChangeProcessingColorSpace_Action(ColorSpace.CreateSrgbLinear()));
    }

    public void UseSrgbProcessing()
    {
        Internals.ActionAccumulator.AddFinishedActions(
            new ChangeProcessingColorSpace_Action(ColorSpace.CreateSrgb()));
    }

    public Guid? DuplicateNode(Guid nodeId)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return null;

        Internals.ChangeController.TryStopActiveExecutor();

        if (!Document.StructureHelper.TryFindNode(nodeId, out INodeHandler node) ||
            node.InternalName == OutputNode.UniqueName)
            return null;

        if (node is IStructureMemberHandler)
        {
            return ImportMember(nodeId, Document);
        }

        Guid newGuid = Guid.NewGuid();

        Internals.ActionAccumulator.AddFinishedActions(new DuplicateNode_Action(nodeId, newGuid));

        return newGuid;
    }

    public void ChangeCelLength(Guid celId, int startFrame, int duration)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new KeyFrameLength_Action(celId, startFrame, duration),
            new EndKeyFrameLength_Action());
    }

    public void DeleteNodes(Guid[] nodes)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        List<IAction> actions = new();

        for (var i = 0; i < nodes.Length; i++)
        {
            var node = nodes[i];
            if (Document.StructureHelper.TryFindNode(node, out INodeHandler nodeHandler) &&
                nodeHandler.InternalName == OutputNode.UniqueName)
                return;

            actions.Add(new DeleteNode_Action(node));
        }

        Internals.ActionAccumulator.AddFinishedActions(actions.ToArray());
    }

    public void ConvertToCurve(Guid memberId)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new ConvertToCurve_Action(memberId));
    }

    public void SeparateShapes(Guid memberId)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new SeparateShapes_Action(memberId));
    }

    public void ExtractSelectedText(Guid memberId, int startIndex, int endIndex, bool extractEachCharacter)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(
            new ExtractSelectedText_Action(memberId, startIndex, endIndex, extractEachCharacter));
    }

    public void UnlinkNestedDocument(Guid id)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new UnlinkNestedDocument_Action(id));
    }

    public void TryStopActiveExecutor()
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();
    }

    public void SetNodeInputPropertyValue(Guid guid, string propertyName, object value)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new UpdatePropertyValue_Action(guid, propertyName, value),
            new EndUpdatePropertyValue_Action());
    }

    public void RecordFrame()
    {
        Internals.ActionAccumulator.AddFinishedActions(new DebugRecordFrame_PassthroughAction());
    }

    public void CreateNestedDocumentFromMember(Guid memberId)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();


        var member = Document.StructureHelper.FindNode<IStructureMemberHandler>(memberId);
        if (member is null)
        {
            return;
        }

        Guid referenceId = Guid.NewGuid();
        var embedded = DocumentViewModel.Build(builder =>
            builder.WithSize(Document.SizeBindable).WithGraph(graph => graph.WithOutputNode(null, null)));
        embedded.Operations.ImportMember(memberId, Document);
        embedded.Operations.InvokeCustomAction(() =>
        {
            using var block = StartChangeBlock();
            Guid? nestedDocId = CreateStructureMember(StructureMemberType.Document, member.NodeNameBindable);

            if (nestedDocId is null)
            {
                embedded.Dispose();
                return;
            }

            Internals.ActionAccumulator.AddActions(
                new UpdatePropertyValue_Action(nestedDocId.Value, NestedDocumentNode.DocumentPropertyName,
                    new DocumentReference(null, referenceId, embedded.AccessInternalReadOnlyDocument())),
                new EndUpdatePropertyValue_Action());
            embedded.Operations.SetFrameRate(Document.AnimationHandler.FrameRateBindable);
            MoveStructureMember(nestedDocId.Value, memberId, StructureMemberPlacement.Above);
            if (nestedDocId.HasValue)
            {
                ReconnectProperties(member, nestedDocId.Value);
            }

            DeleteStructureMember(memberId);
        });
    }

    public void SetFrameRate(int newFrameRate)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new SetFrameRate_Action(newFrameRate));
    }

    private void ReconnectProperties(IStructureMemberHandler from, Guid to)
    {
        foreach (var input in from.Inputs)
        {
            if (input.ConnectedOutput is not null)
            {
                Internals.ActionAccumulator.AddActions(
                    new ConnectProperties_Action(
                        to,
                        input.ConnectedOutput.Node.Id,
                        input.PropertyName,
                        input.ConnectedOutput.PropertyName));
            }
        }

        foreach (var output in from.Outputs)
        {
            foreach (var connectedInput in output.ConnectedInputs)
            {
                Internals.ActionAccumulator.AddActions(
                    new ConnectProperties_Action(
                        connectedInput.Node.Id,
                        to,
                        connectedInput.PropertyName,
                        output.PropertyName));
            }
        }
    }

    public void ResetTransform(Guid member)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new ResetTransform_Action(member));
    }
    
    public void ResetLastBrushToolUseEndPosition()
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;
        
        Internals.ActionAccumulator.AddActions(new ResetLastBrushToolUseEndPosition_Action());
    }

    public void QuickChangeLayerColor(Guid[] layers, Color color)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();
        Internals.ChangeController.TryStartExecutor(new QuickChangeLayerColorsExecutor(layers, color));
    }

    public void AlignSelectedLayers(List<Guid> selected, HorizontalAlignment horizontal, VerticalAlignment vertical)
    {
        if (Internals.ChangeController.IsBlockingChangeActive)
            return;

        Internals.ChangeController.TryStopActiveExecutor();

        Internals.ActionAccumulator.AddFinishedActions(new AlignSelectedLayers_Action(selected,
            Document.AnimationHandler.ActiveFrameBindable, horizontal, vertical));

        InvokeCustomAction(() =>
        {
            Internals.ChangeController.TryStartExecutor(new TransformSelectedExecutor(true));
        });
    }
}
