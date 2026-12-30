# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [8.0.0] - 2026-12-30

- Changed (breaking): text stays inside its container and ends in "…" when shortened
- Changed (breaking): the default `TextWrapMode` is `WordThenCharacter`
- Fixed: Autoformers labels no longer cover their fields
- Fixed: expanding nodes take the space `MaxWidth` leaves beside

## [7.10.0] - 2026-12-27

- Added: timeline #89 #90 #91 #92 #93 #94
- Fixed: Unicode text input

## [7.9.0] - 2026-12-24

- Added: TextEditor YAML, TOML, shell, CSS, HTML, C, C++, Java, Go and Rust syntax highlighting
- Added: tooltips for context menu items
- Added: undo and redo in text fields (Ctrl+Z, Ctrl+Shift+Z, Ctrl+Y)
- Added: TextEditor right click on a diagnostic lists its code actions
- Added: TextEditor word wrap and horizontal scrollbar
- Added: TextEditor diff
- Fixed: text area draws its text from the top
- Fixed: enter/tab on textfields

## [7.8.0] - 2026-12-21

- Added: XML, Markdown, INI and PSS syntax highlighting + C# strings
- Added: major TextEditor enhancements

## [7.7.0] - 2026-12-18

- Added: form sections

## [7.6.0] - 2026-12-17

- Added: Autoformers.Analyzer member-reference diagnostics #179
- Added: explicit form validation and commit policies #183
- Added: typed value dropdowns, custom list insertion and inline editor policies #181
- Added: nested form layout groups with horizontal sizing and padding #180
- Added: conditional form and button attributes #178
- Added: form presentation attributes, inline actions and nested GUI color tints #182

## [7.5.0] - 2026-12-13

- Added: localized text layout #49

## [7.4.0] - 2026-12-09

- Added: stylesheet axis colors for vectors

## [7.3.1] - 2026-12-04

- Changed: several code style optimizations

## [7.3.0] - 2026-12-03

- Added: FilePath and FolderPath attributes

## [7.2.0] - 2026-12-03

- Added: more headless controls #96
- Added: Streaming table retention, follow-tail, and snapshot sorting #246
- Changed: keyboard-opened menus focus their first item

## [7.1.0] - 2026-12-01

- Added: `TreeView` and `TextEditor` using table-features
- Fixed: TreeView and Table stylesheet metrics #244

## [7.0.0] - 2026-11-22

- Added: .NET 11
- Added: `Charts` library #68 #74 #75 #76
- Added: `Table` widget #66.
- Added: `DrawText(ReadOnlySpan<char>)` #245
- Added: `Gui.Post(Action)` #247
- Added: `ButtonGroup` widget #55
- Changed: `Size` is now used by every layout distance #15
- Changed (breaking): Excalibur widgets return ControlNode
- Changed (breaking): more widgets migrated to pss #244
- Changed (breaking): editor colors from pss
- Changed: steady frames allocation #242
- Fixed: harden FileDialog
- Fixed: maintain focus during pointer navigation.

## [6.7.0] - 2026-11-13

- Added: dockable GUI debugger and shared profiling capture adapter #36

## [6.6.0] - 2026-11-05

- Added: shader and video-compositor graph samples #88.
- Improved: render submission diagnostics #20.
- Changed: reuse compiled test outputs.

## [6.5.0] - 2026-10-31

- Added: `Graph` library #62 #83 #84 #85 #86 #87 #224.
- Added: Linux AT-SPI desktop accessibility bridge #226.
- Fixed: deterministic warm-up for the identity allocation gate #167.

## [6.4.1] - 2026-10-26

- Improved: font reuse across text layouts and frames #222.

## [6.4.0] - 2026-10-21

- Added: ordered render effects #130.
- Added: TextEditor control and language services #110.
- Added: streaming Markdown and syntax highlighting #45.
- Added: typography controls and optional text shaping #140.
- Added: `gui.DrawRichText` #44.
- Improved: bounded text layout caching and font invalidation #169.
- Changed: cached `TextLayout` measured by glyph advances #131.
- Changed: standardized NUKE build targets.

## [6.3.0] - 2026-10-15

- Added: game HUD primitives #100.

## [6.2.0] - 2026-10-14

- Added: gamepad focus navigation #115.
- Added: multi touch events and optional gestures #134.
- Added: semantic controller actions #103.
- Added: 9-slice editor and preview controls #98.
- Added: bitmap backgrounds via .pss #187.
- Added: safe and responsive viewports #105.

## [6.1.0] - 2026-10-13

- Improved: `Shape.Mix` and smooth `Shape.Union` sample a coarser anti-aliased distance grid with pooled buffers and return smooth curves, making the PanGui heart demo about four times cheaper per frame.
- Improved: PanGui Airbnb slider dragging and shading, heart stage morphs and distance-based shape blending; refreshed the MusicApp gap plan.
- Added: `.pss` text shadows and ordered glow #190.
- Fixed: AppBar delegates dragging to OS.
- Added: the `test` build target also emits a TRX report.

## v[6.0.0][] 2026-10-10

- Changed (breaking): Excalibur defaults to Material Design 3. The previous look ships as `ExcaliburStyles.Classic` (`SetBaseSheet`).
- Changed (breaking): Node ids are automatic and numeric #167.
- Changed (breaking): GUI data has scopes and animations are keyed and sampled once per frame #174.
- Changed (breaking): Mutable fluent effects use `Draw…` shapes #20.
- Changed (breaking): Stylesheets move to the new `MASS4.Guinevere.Styling` package, and are `.pss` theme files #157 #158 #159.
- Changed (breaking): Excalibur controls are styled by `.pss` instead old `.uss` #160.
- Fixed (breaking): shadows follow CSS `box-shadow` semantics.
- Added: Style value expressions and theme color functions #39.
- Added: Font registry with runtime file/stream registration #161.
- Added: Themeable font and SVG icons #162.
- Added: System color scheme and accent color #163.
- Added: Render on demand by default #186.
- Added: `gui.SetTransform` for drawing, clips and hit testing #176.
- Added: Keyed springs and tweens and property transitions #51.
- Added: Custom style modifiers and animated state transitions #38.
- Added: Color picker from swappable parts #57.
- Added: Explicit per-GUI Excalibur base stylesheet selection #191.
- Added: Desktop file-drop capability and bubbling events across the 4 integrations.
- Changed: Silk.NET, OpenTK and Raylib windows draw with Skia on the GPU; CPU rasterization remains the fallback #186.
- Changed: Render-pass node matching is linear #166.
- Changed: Nodes are reused across frames by identity #168.
- Changed: Examples 02-09 are merged into Example 01.

## v[5.9.0][] 2026-10-06

- Improved: dock tab reordering shows its destination and close-button hover stays inside the tab border
- Added: compact menu titles share menu styling.
- Added: Searchable, virtualized `MultiDropdown` with filtered bulk actions, chips and keyboard navigation; flag-aware `EnumDropdown`, `[EnumButtons]` and `[EnumPaging]`, with mixed enum edits preserving each owner's unrelated flag bits. [#61](https://github.com/MASS4ORG/Guinevere/issues/61).

## v[5.8.0][] 2026-10-05

## v[5.7.0][] 2026-10-03

## v[5.6.1][] 2026-10-02

- Fixed: The forms packages are published as `MASS4.Autoformers` and `MASS4.Autoformers.Excalibur`.
- Fixed: Release versions follow Conventional Commits again: `fix:` releases a patch, `feat:` a minor and `!:` a major version.

## v[5.6.0][] 2026-10-02

- Fixed: The release pipeline stops before tagging when the changelog update fails. This version was only partially published to NuGet; use 5.6.1.

## v[5.5.0][] 2026-10-02

- Added: Attribute-driven forms in three packages: `MASS4.Attributes` (metadata), `Autoformers` (GUI-free form model) and `Autoformers.Excalibur` (`gui.Form` on Excalibur controls).
- Changed: Every package now shares one version line, so the project folders drop the `MASS4.` prefix (`Attributes`, `Autoformers`, `Autoformers.Excalibur`) and the forms packages are published as `Autoformers` and `Autoformers.Excalibur`.

## v[5.4.0][] 2026-09-30

- Fixed: Closing a window from a `CloseRequested` handler no longer wipes its own approval and freezes the host; `Close()` is reentrancy-safe, and OpenGL SilkNET, OpenTK and Raylib hosts gained `CloseRequested`.

## v[5.3.0][] 2026-09-29

- Fixed: A drag source declared with an `object` payload carries it under its own type, so typed `DropTarget<T>` accept it. Tree rows could previously only be dropped on `DropTarget<object>`.
- Fixed: A left click on a tree row settles when the button comes up, so a press that goes on to be a drag no longer selects the row. Added `InteractableElement.OnClickCompleted`; `TreeViewTheme.DragThreshold` tunes the distance that separates the two.
- Changed: Standardized release workflow and target names with Turian.

## v[5.2.0][] 2026-09-28

## v[5.1.0][] 2026-09-27

- Fixed: Text fields keep the caret after edits; double-click selects words around punctuation and triple-click selects all.
- Changed: Simplified stylesheet application and intrinsic sizing; reduced hot-path allocations with benchmark coverage.
- Tests: rendering paths and reducing the top "CRAP" score.
- Added: `RegisterFocusable(claimsArrowKeys:)`; tree views keep focus on arrow keys instead of also moving it.
- Fixed: Text fields keep arrow keys for caret movement; tree row text stays readable when selected.
- Added: Vulkan Silk.NET hosts can veto a window close.

## v[5.0.0][] 2026-09-26

- Breaking: `BeginFrame` and `DrawText` changed parameters, changing their CLR signatures; recompile consumers when upgrading.
- Added: Composable min/max layout expressions and Font Awesome widget icons alongside Noto Emoji fallback.
- Changed: Window integrations configure fonts once; `BeginFrame(canvas)` reuses them, and Vulkan render failures now surface.
- Changed: Wrapped text layout now lives in core and is shared with ordinary text drawing.

## v[4.2.0][] 2026-09-25

## v[4.1.0][] 2026-09-23

- Fixed: Text area caret was never drawn (its node was built only in the render pass)
- Fixed: Scrollbar thumbs show the default cursor instead of their container's
- Added: DOM-style event propagation, node cursor shapes, and hidden/relative/wrapped pointer modes
- Changed: `gui.Input` filters edges handled with `PreventDefault`; use `gui.PlatformInput` for the raw handler
- Removed: `PointerCursor.Hidden`; request `PointerMode.Hidden` instead
- Added: Capability-based platform services and integration conformance checks
- Added: Headless press, toggle, selection, drag, and repeat behaviors with optional control semantics
- Fixed: Tab and dropdown state changes now happen between frames, preventing new trees from blinking before layout
- Added: File browser widget
- Changed: Major rework on some internal type representations, specially Color
- Changed: Enhanced the Drag-and-drop API
- Added: Better styling foundations and showcase
- Changed: Standardized Excalibur control palettes and sizes
- Changed: Excalibur defaults now use independently inheritable style values
- Removed: Obsolete untyped drop targets and single-term unit accessors

## v[4.0.0][] 2026-09-20

### Added

- **Composable layouts:** Mix and interpolate pixels, percentages, ratios, expand, fit-content, and the new `FitLargest` sizing via `UnitValue`.
- **Layout caching:** Added explicit dirty tracking and invalidation for retained layout trees.
- **Docs & Benchmarks:** Added layout performance/migration docs and `Example-90-LayoutBenchmarks`.

### Changed

- **Performance overhaul:** Intrinsic layout measurement is now a bottom-up, linear pass. It allocates zero memory in steady state.
- **Optimizations:** Replaced LINQ with direct loops/reusable buffers, added single-child fast paths, and streamlined scroll offset propagation.

### Breaking Changes

- **Value types:** `Rect` is now a `record struct`. `UnitValue` and `LayoutStyle` have new binary layouts.
- **API removals:** Dropped the `UnitValue(UnitType, float)` constructor and its implicit numeric conversions.
- **Manual invalidation:** Directly writing to a retained `LayoutNode.Style` now requires an explicit `InvalidateLayout()` call (fluent APIs handle this automatically).

#### Upgrade Guide

- Replace null `Rect` references with `Rect?`.
- Build `UnitValue`s using factory methods (e.g., `UnitValue.Pixels`, `UnitValue.FitLargest`) and read final numeric results directly from the calculated node rectangle.
- Call `node.InvalidateLayout()` after mutating style fields directly.
- Recompile any projects referencing `Rect`, `UnitValue`, or `LayoutStyle` to account for structural changes.

## v[3.1.0][] 2026-09-19

- Added: Dialogs
- Fixed: HandleScrollInput allowing scrolling behind
- Fixed: ApplyAncestorClips' content overflow

## v[3.0.0][] 2026-09-18

- Breaking CHANGE: integrations namespaces now use only `Guinevere`
- Fix: avoid embedding duplicate fonts (icons.ttf is a duplicate of NotoColorEmoji-Regular.ttf)
- Change: removal of `DrawTick`, `DrawSubmenuArrow` and `DrawTriangleFilled` in favor of icons/emojis

## v[2.1.0][] 2026-09-17

- Added: Cascaded Menu
- Fix: z-Index for context menus/flyouts/tooltips
- Fix: Treeviewer starting collapsed

## v[2.0.1][] 2026-09-14

- Changed: README

## v[2.0.0][] 2026-09-14

- BREAKING: changing the package name to `MASS4.Guinevere`

## v[1.8.0][] 2026-09-13

- Added: Excalibur controls library
- Changed: Major reorganization of Sample projects

## v[1.7.0][] 2026-09-11

- Added: docking system (`Guinevere/Docking/`, sample `Sample-60-Docking`) — `DockLayout` with tab
  groups, nested splits and floating windows, rendered by `gui.DockSpace(...)`, with drag-to-dock,
  tab reorder, tear-off and close
- Added: draggable borders — `gui.Splitter(ref fraction, axis)` resizes the two flow siblings it
  separates
- Added: out-of-flow positioning (`LayoutNode.Absolute` / `AbsoluteScreen`) and `BlockInput()` for
  overlays
- Added: input simulator

## v[1.6.2][] 2026-09-09

## v[1.6.1][] 2026-09-09

## v[1.6.0][] 2026-09-09

## v[1.5.1][] 2026-05-04

## v[1.5.0][] 2026-05-03

- Changed: update to Dotnet 10
- Changed: update dependencies up to 2026-05-02

## v[1.4.3][] 2025-09-28

## v[1.4.2][] 2025-07-30


- Changed: slight enhancements in the README of all libraries

## v[1.4.1][] 2025-07-28

## v[1.4.0][] 2025-07-27

## v[1.3.0][] 2025-07-27

- Added: Control focus
- Changed: release on code change

## v[1.2.0][] 2025-07-18

- Added: Changelog updater
- Changed: code organization

## v[1.1.0][] 2025-06-26

- Initial release

## v[1.0.0][] 2025-06-25

- First Commit

[Unreleased]: https://github.com/MASS4ORG/Guinevere/compare/v8.0.0...HEAD
[8.0.0]: https://github.com/MASS4ORG/Guinevere/compare/v7.10.0...v8.0.0
[7.10.0]: https://github.com/MASS4ORG/Guinevere/compare/v7.9.0...v7.10.0
[7.9.0]: https://github.com/MASS4ORG/Guinevere/compare/v7.8.0...v7.9.0
[7.8.0]: https://github.com/MASS4ORG/Guinevere/compare/v7.7.0...v7.8.0
[7.7.0]: https://github.com/MASS4ORG/Guinevere/compare/v7.6.0...v7.7.0
[7.6.0]: https://github.com/MASS4ORG/Guinevere/compare/v7.5.0...v7.6.0
[7.4.0]: https://github.com/MASS4ORG/Guinevere/compare/v7.3.1...v7.4.0
[7.3.1]: https://github.com/MASS4ORG/Guinevere/compare/v7.3.0...v7.3.1
[7.3.0]: https://github.com/MASS4ORG/Guinevere/compare/v7.2.0...v7.3.0
[7.2.0]: https://github.com/MASS4ORG/Guinevere/compare/v7.1.0...v7.2.0
[7.1.0]: https://github.com/MASS4ORG/Guinevere/compare/v7.0.0...v7.1.0
[7.0.0]: https://github.com/MASS4ORG/Guinevere/compare/v6.7.0...v7.0.0
[6.7.0]: https://github.com/MASS4ORG/Guinevere/compare/v6.6.0...v6.7.0
[6.6.0]: https://github.com/MASS4ORG/Guinevere/compare/v6.5.0...v6.6.0
[6.5.0]: https://github.com/MASS4ORG/Guinevere/compare/v6.4.1...v6.5.0
[6.4.1]: https://github.com/MASS4ORG/Guinevere/compare/v6.4.0...v6.4.1
[6.4.0]: https://github.com/MASS4ORG/Guinevere/compare/v6.3.0...v6.4.0
[6.3.0]: https://github.com/MASS4ORG/Guinevere/compare/v6.2.0...v6.3.0
[6.2.0]: https://github.com/MASS4ORG/Guinevere/compare/v6.1.0...v6.2.0
[6.1.0]: https://github.com/MASS4ORG/Guinevere/compare/v6.0.0...v6.1.0
[6.0.0]: https://github.com/brmassa/guinevere/compare/v5.9.0...v6.0.0
[5.9.0]: https://github.com/brmassa/guinevere/compare/v5.8.0...v5.9.0
[5.8.0]: https://github.com/brmassa/guinevere/compare/v5.7.0...v5.8.0
[5.7.0]: https://github.com/brmassa/guinevere/compare/v5.6.1...v5.7.0
[5.6.1]: https://github.com/brmassa/guinevere/compare/v5.6.0...v5.6.1
[5.6.0]: https://github.com/brmassa/guinevere/compare/v5.5.0...v5.6.0
[5.5.0]: https://github.com/brmassa/guinevere/compare/v5.4.0...v5.5.0
[5.4.0]: https://github.com/brmassa/guinevere/compare/v5.3.0...v5.4.0
[5.3.0]: https://github.com/brmassa/guinevere/compare/v5.2.0...v5.3.0
[5.2.0]: https://github.com/brmassa/guinevere/compare/v5.1.0...v5.2.0
[5.1.0]: https://github.com/brmassa/guinevere/compare/v5.0.0...v5.1.0
[5.0.0]: https://github.com/brmassa/guinevere/compare/v4.2.0...v5.0.0
[4.2.0]: https://github.com/brmassa/guinevere/compare/v4.1.0...v4.2.0
[4.1.0]: https://github.com/brmassa/guinevere/compare/v4.0.0...v4.1.0
[4.0.0]: https://github.com/brmassa/guinevere/compare/v3.1.0...v4.0.0
[3.1.0]: https://github.com/brmassa/guinevere/compare/v3.0.0...v3.1.0
[3.0.0]: https://github.com/brmassa/guinevere/compare/v2.1.0...v3.0.0
[2.1.0]: https://github.com/brmassa/guinevere/compare/v2.0.1...v2.1.0
[2.0.1]: https://github.com/brmassa/guinevere/compare/v2.0.0...v2.0.1
[2.0.0]: https://github.com/brmassa/guinevere/compare/v1.8.0...v2.0.0
[1.8.0]: https://github.com/brmassa/guinevere/compare/v1.7.0...v1.8.0
[1.7.0]: https://github.com/brmassa/guinevere/compare/v1.6.2...v1.7.0
[1.6.2]: https://github.com/brmassa/guinevere/compare/v1.6.1...v1.6.2
[1.6.1]: https://github.com/brmassa/guinevere/compare/v1.6.0...v1.6.1
[1.6.0]: https://github.com/brmassa/guinevere/compare/v1.5.1...v1.6.0
[1.5.1]: https://github.com/brmassa/guinevere/compare/v1.5.0...v1.5.1
[1.5.0]: https://github.com/brmassa/guinevere/compare/v1.4.3...v1.5.0
[1.4.3]: https://github.com/brmassa/guinevere/compare/v1.4.2...v1.4.3
[1.4.2]: https://github.com/brmassa/guinevere/compare/v1.4.1...v1.4.2
[1.4.1]: https://github.com/brmassa/guinevere/compare/v1.4.0...v1.4.1
[1.4.0]: https://github.com/brmassa/guinevere/compare/v1.3.0...v1.4.0
[1.3.0]: https://github.com/brmassa/guinevere/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/MASS4ORG/Guinevere/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/MASS4ORG/Guinevere/compare/1.0.0...1.1.0
[1.0.0]: https://github.com/MASS4ORG/Guinevere/compare/main...1.0.0
