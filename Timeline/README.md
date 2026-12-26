# MASS4.Timeline

A headless, BCL-only timeline foundation for scene animation, media editors, sequencers and control applications. This project has no Guinevere or engine dependency and can move to a separate repository.

`TimelineDocument` contains immutable tracks, nested track groups, clips, markers and named regions for selections, loops, in/out points or host-defined ranges. GUIDs identify items; names are display text. `BindingKey` identifies a host destination and `PayloadKey` identifies host data. Applications can project existing domain objects into these records without inheriting a timeline base class.

`TimelineTime` stores normalized rational seconds. Use `new TimelineTime(sampleIndex, sampleRate)` for audio samples and `new TimelineFrameRate(30000, 1001).AtFrame(frameIndex)` for fractional video rates. `FromSeconds(double)` is a boundary conversion rounded to nanoseconds. Ranges include their start and exclude their end. Arithmetic throws when the normalized result cannot fit in signed 64-bit components.

Clips map document time to source time independently of placement. Set `PlaybackRateNumerator` and `PlaybackRateDenominator` for exact retiming, including reverse and frozen playback. The double `PlaybackRate` is a convenience path; non-unit values use nanosecond rounding. `SourceOffset`, fades and weights remain independent of the host payload.

`TimelineHistory.Execute` validates an immutable candidate and an optional `ITimelineEditPolicy` before it adds one undo entry. Failed edits preserve the document and history. `TimelineEdits` provides clip move, slip, trim, split, duplicate, delete, ripple and marker movement. `TimelineClipboard` captures immutable clip snapshots, pastes fresh identities on the original or an explicit destination track, and moves clips between tracks while preserving identities. Locked ancestors reject source edits and destination insertion. The host policy controls overlap, gaps and destination compatibility; overlap is permitted by default for blending.

Split clips retain their original local fade window through `TimelineBlendEnvelope`, so samples keep the same weights on either side of the split, including overlapping fades and repeated splits. Moving or slipping a clip retains that window. Trimming to a new boundary resets the retained window and clamps the visible clip fades to the new duration; unchanged trim boundaries preserve the window and history. Use `TimelineEdits.SetFades` to replace the retained window with explicit visible clip fades.

`TimelineCurve<T>` sorts unique key times and uses binary search to sample them. Built-in semantics cover scalar and vector interpolation, shortest-path quaternion interpolation and discrete values such as booleans, enums, object references and application states. Custom `ITimelineValueSemantics<T>` implementations supply other value rules and remain attached when curves are edited. Step, linear and cubic Hermite segments can use ease-in, ease-out, smooth ease-in/out or cubic Bezier time/value easing. Tangents use value units per second. Curves hold their boundary values outside the key range.

`TimelineClipIndex` builds an immutable, augmented interval index for a clip snapshot. Its range and point queries use exact half-open bounds, retain long overlapping clips and return original clip references in document order. The GUI caches an index per immutable track snapshot.

`TimelineEvaluator.Sample` is a pure preview query. It returns active clips, exact source times and fade weights. `TimelineChannel<T>` resolves registered payload curves and blends them through an explicit `ITimelineBinding<T>`. `TimelineProgram` prepares all channel values before calling host bindings; a payload-resolution error cannot partially update a preview. Host binding exceptions are the host's responsibility. An inactive channel does not write or restore its destination, so hosts that need restoration must capture and restore their own baseline state. No reflection, object discovery or device I/O occurs in the library.

`TimelineSequence.Sample` accepts an `ITimelineSequenceResolver` for nested documents and inherits parent weights and source mapping. It rejects cycles and excessive depth. Pass its result to `TimelineProgram.Apply` to evaluate the resolved channels.

Marker traversal is separate from preview. `TraverseMarkers(from, to)` excludes the origin and includes the destination in either direction; equal positions produce no events. A host must divide loop crossings into directed traversals and choose its own loop-boundary event policy. Seeking never dispatches markers automatically. `ITimelineClock` is a host contract; the library does not start a clock, play media or command industrial hardware.

`TimelineJson` stores a validated document in a versioned JSON envelope with exact rational time arrays and bounded import size. Typed curves, payloads, binding implementations and edit history belong to the host asset format and are not embedded in that envelope.

The Guinevere adapter and a scene preview are in `Guinevere.Timeline` and `Examples/Example-05-Timeline`.
