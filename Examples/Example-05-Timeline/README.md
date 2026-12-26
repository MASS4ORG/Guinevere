# Example 05: Timeline

This sample shows a small animated scene beside a timeline, curve editor, and dope sheet. Typed timeline channels resolve each clip's binding and payload keys, then blend overlapping source curves before applying values to the scene. A `Stopwatch` owns transport time.

## Controls

- Click a clip to select it.
- Drag clips across tracks to change their destination. Multi-track selections keep their relative rows.
- Use **Copy**, **Paste**, and **Split**, or Control+C/X/V/D/B for copy, cut, paste, duplicate, and split. Paste starts at the playhead and restores the copied tracks.
- Switch **Tool: Move** to **Tool: Slip** to drag source time while keeping clip placement fixed.
- Switch **Seconds** to **Timecode** to display SMPTE ruler labels.
- Use **Move clip +0.25 s**, **Duplicate**, and **Delete** to edit the selected clip. The scale track has overlapping source curves, so duplicating a clip changes their blend weights.
- Click the timeline ruler to scrub the scene.
- Drag scale or rotation keys in the curve editor to edit their values and times. The dope sheet shares key selection and time zoom.
- Use the mouse wheel to zoom around the pointer and middle-drag to pan in a timeline view.
- Use **Play/Pause** or press Space while the timeline has focus. Press S to stop, and use the left/right arrows to step by one frame.
- Scrub by dragging the timeline ruler. The scene updates from the host transport clock once per frame.
- Use **Add marker** to place a marker at the playhead.

The preview displays object position, scale, rotation, and activation from the evaluated scene state. The example uses original in-code scene values and does not load external assets.
