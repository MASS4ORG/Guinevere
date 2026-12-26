# Example 05: Timeline

This sample shows a scene preview above a timeline, curve editor and dope sheet. Drag the horizontal divider to resize the preview. Use the header dropdown to switch between Graphite, Paper and High contrast. Typed timeline channels resolve each clip's binding and payload keys, then blend overlapping source curves before applying values to the scene. A monotonic clock owns transport time.

## Controls

- Click a clip to select it.
- Drag clips across tracks to change their destination. Multi-track selections keep their relative rows.
- Use **Copy**, **Paste**, and **Split**, or Control+C/X/V/D/B for copy, cut, paste, duplicate, and split. Paste starts at the playhead and restores the copied tracks.
- Switch **Move tool** to **Slip tool** to drag source time while keeping clip placement fixed.
- Choose **24 fps**, **30 fps**, **60 fps** or **29.97 fps** for exact frame placement. Select **Free time** for placement between frames. **Grid** controls the display of frame lines independently.
- Use **Duplicate** and **Delete** to edit the selected clip. The Scale and Scale accent tracks blend to the same scene property. Select Scale accent and drag its top fade handles horizontally. Drag the middle weight handle vertically to change how strongly the accent contributes.
- Use **Fit project** to fit clips, markers, regions and keys in the shared view. Press F to fit the focused editor's content or Shift+F to fit its selection. The scrollbar under the dope sheet moves clips, curves, and keys together. Use the vertical scrollbar to move through tracks and the wheel over the dope sheet to move through key lanes.
- Drag empty timeline or key-lane space to select a box of items. Control and Shift extend the selection. **Group** and **Ungroup** control persistent clip membership.
- Use the Transform track expander to collapse and expand its child tracks. Pointer shapes and hover, selection and drag colors show available edits. **Stripes** and **Borders** independently toggle row decoration.
- Switch **Seconds** to **Timecode** to display SMPTE ruler labels.
- Click the timeline ruler to scrub the scene.
- Drag scalar or Position.X/Y/Z keys in the curve editor to edit their values and times. Curves and tangent lines follow the drag before release. The dope sheet shares key selection and time zoom; use its wheel to scroll lanes and Control+wheel to zoom.
- Use the mouse wheel to zoom around the pointer and middle-drag to pan in a timeline view.
- Use **Play/Pause** or press Space while the timeline has focus. Choose **0.5×**, **1×**, **1.5×** or **2×** to change speed at the current playhead. Press S to stop, and use the left/right arrows to step by one frame.
- Scrub by dragging the timeline ruler. The scene updates from the host transport clock once per frame.
- Use **Marker** to place a named event marker at the playhead. The markers appear as colored diamonds in the ruler.
- **Undo** and **Redo** traverse clip and key edits in the order they occurred.

The preview displays object position, scale, rotation, and activation from the evaluated scene state. The example uses original in-code scene values and does not load external assets.
