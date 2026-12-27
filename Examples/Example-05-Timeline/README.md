# Example 05: Timeline

A small animation editor. From top to bottom it shows the scene preview, the timeline, the curve editor and the dope sheet. Drag any divider to resize the panes. The scrollbar at the bottom moves all views through time together.

Typed timeline channels resolve each clip's binding and payload keys, blend overlapping source curves and apply the values to the scene. A monotonic clock owns transport time.

## Toolbar

Hover a button to see its name.

- **Transport:** stop and go to start, previous frame, play or pause, next frame, go to end, loop and playback speed. Loop is on at start. Without loop, playback stops at the end and the next play starts over.
- **Editing:** undo, redo, split at the playhead, duplicate, delete selected clips and keys, add marker, group, ungroup and the move or slip tool.
- **View:** time mode, time format, frame grid, row stripes, borders, fit project and fit selected clips.

The header dropdown switches between the Graphite, Paper, High contrast and Studio themes. The status bar shows hints and rejected edits on the left and the selection on the right.

## Frame rate

Choosing 24, 30, 60 or 29.97 fps moves every clip, marker, region and key onto that frame grid. One undo restores both the old timing and the old mode. With a fixed rate, the displayed and evaluated time is always a whole frame.

**Free time** places items between frames and moves nothing when selected.

## Markers

The diamonds in the ruler are named event markers, such as the moment a take starts. Drag one to move it. **Add marker** places a new one at the playhead.

## Editing

- Click a clip to select it. Drag it along its track or to another track.
- Drag a clip edge to trim it. With the slip tool, drag the clip to move its source time instead.
- Drag empty space to select several items. Control and Shift extend the selection.
- Select **Scale accent** and drag its top handles to change its fades. Drag the middle handle up or down to change how strongly it contributes.
- Drag keys in the curve editor to change their time and value. Click a channel name to hide it, or Alt-click to show only that channel.
- The wheel zooms time and middle-drag pans.

## Keyboard

These work in the view that has focus.

| Keys | Action |
| --- | --- |
| Space | Play or pause |
| S | Stop |
| Left, Right | Previous or next frame |
| F, Shift+F | Fit all or fit the selection |
| Control+C, X, V | Copy, cut, paste at the playhead |
| Control+D, B | Duplicate, split |
| Control+A | Select all |
| Control+Z, Y | Undo, redo |
| Delete | Delete the selection |
