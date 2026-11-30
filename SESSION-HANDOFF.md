# PixiEditor fork — session handoff

Latest update: a later 2026-11-23 layer isolation audit and deploy supersede the original
test counts and assembly hash below; see section 9.


Written 2026-11-23, at the end of a long session. Everything below is current as of the last
deploy (`PixiEditor.dll` md5 `2875049e63464e305476ae3388856d80`).

This is a personal fork of PixiEditor at `C:\Projects\PixiEditor`, where the owner adds the
features they want as a pixel artist. Sessions are usually opened from `C:\Projects\SoftPop`
(a separate Unity game), so the working directory is often *not* this repo.

---

## 1. Hard constraints

- **No PC control.** The owner revoked desktop-control privileges earlier. Do not call any
  `mcp__computer-use__*` tool, do not drive the GUI, do not launch the app. **Nothing about the UI
  can be verified by hand** — say so plainly rather than implying a UI change was checked.
- **Never write to the owner's config outside the repo.** `%APPDATA%\PixiEditor\*`,
  `%LOCALAPPDATA%\PixiEditor\*`, preferences, layouts and keybinds are off limits unless they name
  the file and say to change it. (A keybind wipe on 2026-11-09 is why.) Reading for diagnosis is
  fine. Exception granted once, explicitly, for `render_api.config` when switching render backends.
- **Attribution.** Commit messages end with `Co-Authored-By: Claude Opus 5 <noreply@anthropic.com>`.
  PR descriptions end with `🤖 Generated with [Claude Code](https://claude.com/claude-code)`.

## 2. The working loop

Run from `C:/Projects/PixiEditor`.

```
# build + deploy (this also copies into the launch folder)
cd src && dotnet build PixiEditor.Desktop/PixiEditor.Desktop.csproj -r win-x64 -v:q --nologo

# tests
dotnet build tests/PixiEditor.Tests/PixiEditor.Tests.csproj --nologo -v:q
./tests/PixiEditor.Tests/bin/Debug/net10.0/PixiEditor.Tests.exe -parallel none
#   -class "PixiEditor.Tests.SomeTests" to filter
```

- **The app must be closed to deploy.** While `PixiEditor.Desktop.exe` runs, the copy fails with
  MSB3021/MSB3027 on every locked DLL. Check with `Get-Process PixiEditor*`; ask the owner to close
  it, never kill it (unsaved work).
- **Verify deployment by md5, never timestamps.** Compare the built assembly against the one in the
  launch folder `src/PixiEditor.Desktop/bin/Debug/net10.0/win-x64/`:
  - `src/PixiEditor/bin/Debug/net10.0/win-x64/PixiEditor.dll`
  - `src/PixiEditor.ChangeableDocument/bin/Debug/net10.0/win-x64/PixiEditor.ChangeableDocument.dll`
  - `src/ChunkyImageLib/bin/Debug/net10.0/ChunkyImageLib.dll` (no RID subfolder)
  - `src/Drawie/src/Drawie.Interop.Avalonia.OpenGl/bin/Debug/net10.0/...dll`
- **Also check the symbols landed**, by byte-searching the deployed DLL. Type and member names are
  UTF-8 in metadata; C# string literals are UTF-16 (`s.encode('utf-16-le')`); embedded
  `AvaloniaResource` JSON such as `en.json` is UTF-8.
- Other suites worth running when the change is in their area:
  `tests/ChunkyImageLibTest` (55 tests), `tests/PixiEditor.ChangeableDocument.Tests` (6).

### Test suite facts

- **708 tests pass** as of this handoff, 0 failures.
- The suite runs headless on **Vulkan**, so the OpenGL interop path has *no* coverage.
- `PixiEditor.Tests` can see internals of `PixiEditor` and (added this session)
  `PixiEditor.ChangeableDocument`.
- `HomeTabTests.TheStartScreenKnowsHowWideItWantsToBe` **flakes** — an Avalonia cross-thread error
  in test *cleanup*, seen once in a full run, not reproducible in isolation or on a re-run. Not
  believed related to any change here.

## 3. Tooling gotchas that cost real time

- **Files have mixed line endings.** Edit with Python patch scripts that read
  `encoding="utf-8-sig", newline=""`, build patterns as
  `"\r?\n".join(re.escape(l) for l in old.split("\n"))`, replace with CRLF when the match contains
  CRLF, preserve the BOM, and **assert the match count**. Scripts go in the scratchpad.
- **Never write `open(p, "wb").write(...)` inline.** The open truncates before the argument is
  evaluated; a failure there empties the file. (It destroyed `ChunkyImage.cs` once this session;
  recovery was `git show HEAD:path`, converting LF→CRLF, then replaying the patch scripts.)
- Bash heredocs collapse `\\` into `\`. Quote the delimiter (`<<'PY'`) and avoid backslash escapes.
- `strings` is **not** available. Byte-search with Python.
- `dotnet-dump 10.0.750501` is installed. The crash dumps Windows keeps in
  `%LOCALAPPDATA%\CrashDumps` are **minidumps**: `clrthreads`/`pstacks` work, every heap command
  returns nothing. Full-heap dumps need the WER `LocalDumps` registry key (`DumpType=2`), which is
  a system setting — ask the owner to set it, don't do it.
- `dotnet-dump --type Heap` inflates the target's working set by touching every page. Do not read
  that growth as a leak (this was reported as a leak once, wrongly, and corrected).

## 4. House style

Taken from the owner's standards and the surrounding code:

- Simple over clever; reuse what exists before adding.
- **Comments explain *why*, and name the fault they guard against.** Most of this codebase's
  comments are written that way; match it. Same for test names and test comments.
- Pure logic gets pulled into a small static helper so it can be tested without a canvas —
  `HiddenLayers`, `SoloView.PlanRestore`, `ArrowKeyNudge`, `LayerEffects`, `ReplayExport`,
  `ImageNoise`, `LineToolbarHelper`. Follow that pattern; it is how anything is testable here.
- No bare `Debug.Log`; use the standardised `Log` system with tags.
- **Measure before optimising.** Two assumptions were wrong this session (PNG encode dominating a
  timelapse capture; brush-graph execution dominating a stroke). Both were settled by a temporary
  instrumented test, which was then deleted.

## 5. Uncommitted work

**Nothing has been committed.** Branch `master`, HEAD `1c66d0dc2`, with **48 modified files and 23
new ones** in the working tree. `src/Drawie` is a dirty submodule, deliberately never staged, but it
is a ProjectReference so it rebuilds.

Grouped by feature, oldest first:

| Work | Headline files |
|---|---|
| Pen lag fix (History panel) | `HistoryRows.cs`, `HistoryEntryViewModel.cs`, `HistoryPanelTests.cs` |
| Arrow-key nudge | `ArrowKeyNudge.cs`, `SelectionViewModel.cs`, `ArrowKeyNudgeTests.cs` |
| Brush ghost-outline latches | `BrushShapeOverlay.cs`, `Viewport.axaml.cs` |
| Solo view + show-all-layers button | `SoloView.cs`, `HiddenLayers.cs`, `LayersManager.axaml`, `IDocument.cs` |
| GL shared context (crash/leak) | `src/Drawie/.../OpenGlRenderApiResources.cs` |
| Timelapse throttle | `TimelapseThrottle.cs`, `TimelapseRecorder.cs`, `TimelapseSettings.cs` |
| Overwrite blend + its opacity | `BrushBlendMode.cs`, `ChunkyImage.cs` |
| Alt+arrow move-all-layers | `TransformSelectedExecutor.cs`, `SelectionViewModel.cs` |
| Add-noise effect | `ImageNoise.cs`, `PixelEffectNodes.cs`, `ImageNoiseTests.cs` |
| Shading from the canvas edge | `EdgeShader.cs`, `EdgeShaderTests.cs` |
| Per-layer effects button | `LayerEffects.cs`, `LayerEffectPopup.axaml{,.cs}`, `ApplyLayerEffect_UpdateableChange.cs` |
| Replay export window | `ReplayExportPlan.cs`, `ReplayExportPopup.axaml{,.cs}`, `TimelapseViewModel.cs` |
| Native frame/encode leaks | `FFMpegRenderer.cs`, `ImgFrame.cs`, `UniversalFileEncoder.cs`, `DocumentViewModel.Serialization.cs`, `Exporter.cs`, `MagicWandVisualizer.cs` |
| Delete-layer fix | `DocumentOperationsModule.cs`, `DeleteLayerTests.cs` |
| Brush stroke cost | `BrushEngine.cs`, `BrushStrokeCostTests.cs` |
| Line tool minimum width | `LineToolbarHelper.cs`, the two line tool view models, `ToolSizeTests.cs` |

The owner has passed over several offers to commit this. **Do not keep offering.** If asked, group
it into sensible commits rather than one lump.

## 6. Open problems

### 6a. Line tool: undo does not reopen the adjustment phase — REVERTED, UNSOLVED

The ask: Ctrl+Z after applying a line should put it back under its handles, the way
`343f922fb` made shapes do. **Three attempts, all wrong, all reverted.** `LineExecutor.cs` and
`ILineToolHandler.cs` are byte-identical to their committed state again.

What was built and removed: a `LineReopenData` record on `ILineToolHandler`, remembered in
`OnTransformApplied`/`ForceStop`, reopened from `LineExecutor.Start()`'s non-vector branch,
with a `reopenedFromUndo` guard copied from `DrawableShapeToolExecutor`.

Symptoms reported, in order: (1) nothing reopened; (2) after the reopen was added, *undo could not
get past the reopened line*; (3) after the `reopenedFromUndo` guard was added, still stuck — "it
gets stuck in, well, adjusting the line".

What is known:

- The **vector** line tool already reopens, from the layer's own `EmbeddedShapeData`. Only the
  **raster** path lacked it (a raster line is pixels once applied).
- `RasterLineToolExecutor.UseGlobalUndo => false`, so its `CanUndo` depends on the **local**
  `UndoStack`. `VectorLineToolExecutor.UseGlobalUndo => true`, so its `CanUndo` is always false and
  Ctrl+Z always goes to the document history.
- `SimpleShapeToolExecutor.BlocksOtherActions => ActiveMode == ShapeToolMode.Drawing`, so a
  reopened Transform state does **not** block `Undo()`.
- `UndoStack` drains correctly (`UndoCount` reaches 0, `Undo()` returns null at the bottom).
- `LineToolOverlayViewModel.Show` only *assigns* `AddToUndoCommand`; the view
  (`LineToolOverlay.cs:285`) executes it on pointer release only. So `ApplyState` → `Show` does not
  push undo states.
- `DocumentOperationsModule.Undo()` routes to `OnMidChangeUndo` only when `CanUndo`, then returns
  early if a blocking change is active, then `TryStopActiveExecutor()` + `Undo_Action`.
- `UndoViewModel` calls `OnPostUndoInlet()` after an undo; `ShapeTool.OnPostUndoInlet` re-selects
  the tool, which restarts the executor — that is the mechanism that makes a reopen possible.

Reading all of that gives a trace that *should* escape after two presses. It does not. **The model
is wrong somewhere only the running UI shows.** Do not attempt a fourth fix by reading. The agreed
next step is **temporary tagged logging** in `DocumentOperationsModule.Undo()`,
`LineExecutor.Start()`, `LineExecutor.ForceStop()` and the reopen, then one reproduction from the
owner, then read the log. A cheap partial oracle: watch the History panel while pressing Ctrl+Z — if
its entry count does not move, the keypress never reached the document.

### 6b. Skia `SKImage` finalizer crash — partly addressed, object unidentified

2026-11-19 18:43, `0xC0000005` in `coreclr.dll`:
`sk_refcnt_safe_unref` ← `SKImage.Dispose` ← `SKNativeObject.Finalize` ← `GC.RunFinalizers`.
A leaked Skia image, freed on the finalizer thread, unreffing memory already gone.

Eight real native leaks were found and fixed (section 5, "Native frame/encode leaks"): the
`Snapshot().Encode()` chain leaked both objects in several save/export paths, one of them on the
**autosave** path; `ImgFrame.Dispose()` releases only the bitmap it encodes, **not** the image it
was handed, so every replay export leaked every frame; and `DisposeStream` sat after the await
rather than in a `finally`.

**But none of those can be the crashing object**: Drawie keeps every image it creates in a
`ConcurrentDictionary<IntPtr, T>` of *strong* references, so a leaked Drawie image is pinned and
can never be finalized. The finalized `SKImage` was created outside that table — most likely inside
Avalonia's own Skia layer (this is the `12.1.4-pixilonia` fork). Identifying it needs a full-heap
dump; the minidumps on disk have no heap.

Earlier, separate crashes in the same area: heap corruption (`0xC0000374`) in the OpenGL interop
(see the shared-context change in `OpenGlRenderApiResources.cs`), and a one-off
`NullReferenceException` in `Avalonia.Skia.GeometryImpl.PathContainsCore` during hit-testing — an
Avalonia geometry with a null `SKPath`; unexplained, not reproduced.

Also known: Vulkan is broken on this machine. Four live dumps showed the render thread spinning in
`VulkanKhrRenderTarget+RenderingSession.Dispose()` with an identical stack pointer, consuming
271.8 of 272 CPU-seconds. The owner is on OpenGL and should stay there.

### 6c. Brush lag on fast strokes — measured, partly improved

The engine lays **one dab per pixel travelled**, so cost follows distance, not pointer events
(400px took 15.0ms as one event, 14.6ms as 41). About 20µs per dab, split four ways with no single
culprit. Removed the largest avoidable slice: `GetRequirements` was hashing the whole brush graph
once per dab to validate a cache (1.2ms of 7.9ms on a 400px stroke, now 0.1ms); `BrushEngine` keeps
`GraphHashChecks` and `StampCount` as cheap counters, and `BrushStrokeCostTests` pins the
invariant.

The rest is inherent to one-dab-per-pixel, which for pixel art is the correct behaviour — fewer
dabs changes the look of translucent brushes. **The artist's lever is the brush's own `Spacing`**
(default 0 = every pixel): at 25% on a 40px brush, 51 dabs instead of 401. Tell them that rather
than changing the default.

Not measured: the renderer that runs per event after the engine (`SceneRenderer`), which cannot be
driven headlessly. More lag may live there.

### 6d. Smaller things left open

- **Timelapse capture is on the UI thread.** Moving the GDI window grab off it was offered and
  deferred in favour of the throttle. `WindowScreenCapture.TryCapture` was read closely and its
  buffer sizing, stride, top-down height and handle cleanup are all correct.
- **Glow does nothing on a fully opaque layer** — the light is built at the artwork's alpha edge,
  so a layer with no transparency has nothing to glow from. Inherent, not a bug; the per-layer
  effects popup does not warn about it.
- **Overwrite ignores brush opacity on the `Src` path** — fixed for the layer case by mixing the
  chunks by hand in `ChunkyImage`, but worth knowing the mechanism: `SetOpacity` lives in a paint
  the Src path never draws.
- Subtract blend mode needs `ChunkyImage` to accept a `Blender`.
- Gradient reopen was never implemented.
- The lasso and magic wand have no cursor.

## 7. Verification debt

Everything below was built this session and **has never been exercised by hand**, because desktop
control is revoked. Tests cover the logic underneath, not the UI:

- The per-layer **effects button and popup** (`LayerEffectPopup`) — layout, bindings, the
  preview/apply/cancel path, and whether a cancelled effect leaves the layer untouched.
- The **replay export window** (`ReplayExportPopup`) — the summary panel's parameterised strings,
  and the progress bar during a render.
- The **show-all-layers button** in the layers panel header.
- **Alt+arrow** move-all-layers (Avalonia's access-key handling could swallow Alt+arrow).
- The **GL shared-context** change, which the headless suite cannot reach at all.
- The **canvas-edge shading** change, which alters existing documents that use the Shade Edges node
  (a layer filling the canvas now picks up shade along the border where it had none).

When any of these comes up, ask the owner to check the specific thing rather than claiming it works.

## 8. Suggested opening message for the new chat

> Continuing work on my PixiEditor fork at C:\Projects\PixiEditor. Read SESSION-HANDOFF.md in that
> repo first — it has the build/deploy recipe, the constraints (no PC control), what's uncommitted,
> and the open problems. Then <the thing you want>.

---

## 9. Layer isolation audit — 2026-11-23, later session

The owner reported five or more layers appearing merged without an explicit merge, with changes
persisting through save, and Shade apparently accounting for more than the selected layer. No
original damaged document or exact triggering sequence was available. A concrete persistent pixel
contamination path was reproduced; it is not proof of the exact sequence in the owner's document.

### Fixed, with failing-before / passing-after regressions

- **Replace flood fill with Reference All copied other layers into its destination.**
  `FloodFillHelper` seeded replacement chunks from the combined reference image, baking unrelated
  pixels into the selected layer even outside the filled region. Both `FloodFill_Change` and the
  live `FillArea_UpdateableChange` now supply the actual destination image separately. References
  determine fill boundaries; unfilled pixels come from the destination. Reference caches now own
  and dispose all acquired reference chunks with `using` instead of ad-hoc repeated disposal.
- **Shade, Fill, Outline, and Gradient stayed attached to an old selected layer.** Their live
  executors now finish when the primary selected member changes. Reselecting the same member
  leaves the live adjustment intact.
- **Zoom and spin blur in the layer effects popup used pixel coordinates as normalized centres.**
  `LayerEffects` now passes `(0.5, 0.5)`, matching the pixel routines and corresponding graph nodes.
- **Replacing effects could not erase the last opaque pixel.** `LiveOverlayChange` now includes
  the original opaque extent when computing replacement bounds. Reduce Noise removing an isolated
  speck is covered, including undo.
- **Shade angle drags recorded every intermediate angle in local undo.** The owner reported this
  during the audit. Pointer moves still preview live, but history records the released angle once.
  The initial click-drag creates one shade; subsequent re-aim drags each add one adjustment.
  The owner confirmed this was dragging on the canvas; toolbar slider gesture grouping has
  not been established or changed.

### Verification and deployment

- New `tests/PixiEditor.Tests/LayerIsolationTests.cs`: **19 passing cases** covering live/legacy
  fills, transparent replacements, overlays, shading against the target layer's own colour edge,
  layer effects, undo/redo, switching layers, angle drags, and native `.pixi` serialization/reload
  preserving six independent layers and their pixel arrays.
- Initial existing suite baseline: **720 passed**. Final full editor run: **739 passed**.
- `ChunkyImageLibTest`: **55 passed**. `PixiEditor.ChangeableDocument.Tests`: **6 passed**.
- One earlier full run hit the known Avalonia cross-thread cleanup flake, this time in
  `HomeTabTests.TheViewLocatorFindsTheHomeTabsView`. The final full run passed without errors.
- Built/deployed with the handoff's `win-x64` desktop command after the owner saved and closed
  the app. No app launch, GUI control, or preference changes were made by the agent.
- Deployed DLLs match build outputs byte-for-byte (MD5):
  - `PixiEditor.dll`: `1b869e95fe3976ce36830ccaf193a020`
  - `PixiEditor.ChangeableDocument.dll`: `cdd1ca2e3f68c3ea07dad94e1752b17a`
  - `ChunkyImageLib.dll`: `a6499041b19cf20cdb7690505d58ec9b`
  - `Drawie.Interop.Avalonia.OpenGl.dll`: `7e81dc5a971e2c61bc3f4edb0830d31b`
- Deployed metadata checked for `destinationImage`, `LiveOverlayChange`, `ShadeToolExecutor`, and
  `OnMembersSelected`. Test/build logs are in the ignored editor test output folder, named
  `layer-audit-*`, `layer-isolation-*`, `shade-drag-*`, `chunky-audit-*`, and `document-audit-*`.
- All work remains uncommitted. Preserve the earlier dirty working tree and dirty Drawie submodule.

### Limits

The new headless cases demonstrate that the reproduced contamination is fixed and that raw Shade
changes operate on their target layer. They do not establish that every possible source of an
unrequested merge is fixed. UI and OpenGL remain unverified. Already saved contaminated pixels are
not automatically separated by these fixes; recovery would need history or an earlier document.

---

## 10. Merge Down undo investigation + overlay suppression fix — 2026-11-30

### Merge Down → Ctrl+Z: not reproduced, and the document model is clean

The owner reported that undoing a Merge Down leaves one layer's pixels baked into the other.
**It was not reproduced.** What was checked, all headless, all passing:

- `tests/PixiEditor.Tests/MergeUndoTests.cs`, **14 cases**: the exact action sequence
  `DocumentOperationsModule.MergeStructureMembers` queues (create, name, combine, delete each
  source, one `ChangeBoundary`) over two and three layers, overlapping artwork, an active
  selection, non-default blend mode and opacity, `ClipToPreviousMember` on either side, stacked
  merges undone one at a time, a live uncommitted fill, a 600px canvas spanning nine chunks
  (the 16px cases all sit inside a single 256px chunk), layers smaller than the canvas, and
  redo-then-undo. Two of them drive the **real command path** end to end through
  `DocumentOperationsModule` + `ActionAccumulator` + `Operations.Undo()`.
- **The owner's own documents.** A throwaway probe loaded three autosaves read-only
  (`48d1c2d5`, `69595eeb`, `a352a8a3`; 21-22 layers each) and ran a real Merge Down plus undo on
  **every adjacent layer pair — 64 in total**. Every layer came back pixel-identical and no extra
  layer was left behind.
- **Save and reopen after the undo**, for all 64 pairs, comparing the multiset of layer image
  hashes (a reopened `.pixi` gets fresh ids and need not list layers in the same order, so
  matching by id or position gives false faults - that mistake was made first). No image lost,
  gained or altered.

So the corruption is **not** in the merge changes, the undo stack, or `.pixi` serialization.
`CombineStructureMembersOnto_Change` draws only into the new layer; `DeleteStructureMember_Change`
snapshots each source after the combine and restores it exactly.

**Deployment was confirmed current**, not stale: build and launch-folder copies match byte for
byte — `PixiEditor.dll` `da383e3f151c034e8ab1fca1b3cbab99`,
`PixiEditor.ChangeableDocument.dll` `e9a98f4694930c5cdbacd70bc23200e2`,
`ChunkyImageLib.dll` `5084bcb496847e7b48bc67b7360eedd5`. The merge code lives in
ChangeableDocument, so checking `PixiEditor.dll` alone would not have settled it.

What is left is the layer the headless suite cannot reach: the previews in the Layers panel, the
scene render, and where Ctrl+Z actually goes while a tool executor is live. **Next step is the
handoff's own playbook for this** (see 6a): temporary tagged logging in
`DocumentOperationsModule.Undo()`, `CombineStructureMembersOnto_Change.Revert()` and
`DeleteStructureMember_Change.Revert()`, one reproduction from the owner, then read the log.
No crash logs exist in `%LOCALAPPDATA%\PixiEditor\crash_logs`, so nothing is throwing during undo.

### Brush and eraser lost their ghost outline — two real faults, both fixed

Reported mid-session: the eraser and then the brush stopped displaying their bounds, "recurring".

1. **A latched overlay suppressor.** `ColorPickerToolViewModel` and `MoveViewportToolViewModel`
   added their suppressor to `ActiveDocument` on select and removed it from `ActiveDocument` on
   deselect — two separate reads of a property that changes. **Alt switches to the colour picker
   transiently**, so changing tab or closing the document in between removed it from the wrong
   document, or skipped the removal entirely via an `ActiveDocument == null` early return. The
   first document stayed suppressed for the rest of the session, and
   `Overlay.SuppressEventsProperty` is bound on every overlay — so `BrushShapeOverlay` stopped
   receiving `OnOverlayPointerMoved`, never called `UpdateBrushShape`, and `BrushShape` stayed
   null. That is the missing outline, and it explains why it affected brush and eraser alike and
   kept coming back.
   New `src/PixiEditor/Models/Tools/OverlaySuppression.cs` holds the document it suppressed and
   lifts it from that one. `DocumentViewModel` now implements its `IOverlaySuppressible`.
   `MoveViewportToolViewModel` also keeps the document it subscribed `TransformShowStateChanged`
   on, which had the same wrong-document hazard.

2. **A NullReferenceException selecting a brush tool with no document open.**
   `BrushBasedToolViewModel.OnToolSelected` guarded `ViewModelMain.Current` but not
   `ActiveDocument`, so picking a brush tool on the start screen threw. The throw happens at
   `ToolsViewModel.SetActiveTool` line ~533 and abandons the rest of the switch: `tool.IsActive`
   is never set and `SetToolCursor` never runs. Verified failing before the fix and passing after.

`tests/PixiEditor.Tests/BrushOverlayTests.cs`, 5 cases, covers both.

### Verification

- `PixiEditor.Tests`: **788 passed**, 0 failed. `ChunkyImageLibTest`: 55.
  `PixiEditor.ChangeableDocument.Tests`: 6.
- **Not deployed.** `PixiEditor.Desktop` was running (pid 28892, started 11:02) for the whole
  session, so nothing was copied to the launch folder. The overlay fix is built but **not** in the
  running app. Deploy once the owner has closed it.
- No GUI control, no app launch, no preference or artwork writes. The owner's autosaves were
  opened read-only; the merge probes wrote only to a temp folder, which was deleted.
- Neither overlay fix can be confirmed by hand from here (see section 7). Ask the owner to check
  that the outline survives: hold Alt, switch tab, release; and pick a brush tool on the start
  screen before opening a document.

### Deployed 2026-11-30 12:0x, with the probe in it

Owner closed the app; built with the handoff's `win-x64` desktop command. All four assemblies
match their build outputs byte for byte (MD5):

- `PixiEditor.dll`: `b088835dd08145dbe83e3e63bd1981a5` (overlay fixes)
- `PixiEditor.ChangeableDocument.dll`: `09f43718bff370e94297aa135850a26c` (merge probe)
- `ChunkyImageLib.dll`: `5084bcb496847e7b48bc67b7360eedd5` (unchanged, nothing touched it)
- `Drawie.Interop.Avalonia.OpenGl.dll`: `7e81dc5a971e2c61bc3f4edb0830d31b` (unchanged)

Symbols confirmed present in the deployed metadata: `MergeProbe`, `Fingerprint` and the UTF-16
literal `merge_probe.log` in ChangeableDocument; `OverlaySuppression`, `IOverlaySuppressible`
and `SuppressOn` in PixiEditor. `merge_probe.log` does not exist yet - it is created on the
first merge, so the owner's reproduction starts from an empty file.


### Merge probe logging — added 2026-11-30, TEMPORARY

Static tracing is exhausted (above), so the next reproduction is instrumented.
`src/PixiEditor.ChangeableDocument/Helpers/MergeProbe.cs` appends to
**`%LOCALAPPDATA%\PixiEditor\merge_probe.log`** (a new file, created on the first merge; it is not
config and nothing else reads it). Every write is wrapped so the probe can never break the editor.

`MergeProbe.Fingerprint` is a layer's **committed** pixels in one line - opaque count, tight
bounds and a hash - because committed pixels are what a merge snapshots and an undo restores.
Call sites:

| Where | What it tells you |
|---|---|
| `DocumentOperationsModule.MergeStructureMembers` | which members the command passed, and `keepNameOf` - distinguishes Merge With Below / Above / All Selected |
| `CombineStructureMembersOnto_Change.Apply` | `asked to merge` vs `resolved to`: a longer resolved list means `ClipToPreviousMember` pulled in a layer that will **not** be deleted |
| same, per source | each source layer's fingerprint going into the merge |
| `RasterMerge` | the target before and after commit, and how many chunks were snapshotted for undo |
| `DeleteStructureMember_Change.InitializeAndValidate` | `live=` vs `saved=` - if these differ the undo snapshot is already wrong |
| `DeleteStructureMember_Change.Revert` | what was actually restored |
| `CombineStructureMembersOnto_Change.Revert` | the target and every source at revert time |
| `DocumentOperationsModule.Undo` | whether Ctrl+Z went to the document or to a tool's own undo stack |
| `DocumentChangeTracker.Undo` | the change types in each packet one Ctrl+Z pops |

Reading it: on a healthy merge a source layer's hash is **identical** at the source line, at
`live=`, at `saved=` and at `restore`. The first line where it diverges is the fault. If
`Undo pressed` says it routed to a tool's undo stack, or the packet line does not contain
`CombineStructureMembersOnto_Change`, then Ctrl+Z never undid the merge at all.

A verified-healthy run looks like this (from the headless suite):

```
[----] MergeStructureMembers [274be913, 6513b2f3] keepNameOf=6513b2f3 blocking=False
[combine] asked to merge [274be913, 6513b2f3], resolved to [274be913, 6513b2f3]
[combine]   source 6513b2f3 'Bottom' opaque=16 bounds=1,1 4x4 hash=7dc666c5
[delete] snapshot 6513b2f3 'Bottom' live=...hash=7dc666c5 saved=...hash=7dc666c5
[undo] reverting packet source=User [CreateStructureMember_Change, StructureMemberName_Change,
       CombineStructureMembersOnto_Change, DeleteStructureMember_Change, DeleteStructureMember_Change]
[delete] restore 6513b2f3 'Bottom' opaque=16 bounds=1,1 4x4 hash=7dc666c5
```

**Remove `MergeProbe.cs` and its nine call sites once the trigger is known.**

Two further merge cases were added to `MergeUndoTests.cs` after the owner reported the leftover
pixels landing in the layer merged *into*: Merge With Above (members in the other order, the
upper layer kept) and Merge All Selected (three members, no `keepNameOf`). Both pass, so that
direction is not reproducible headlessly either. `PixiEditor.Tests` now **790 passed**.
