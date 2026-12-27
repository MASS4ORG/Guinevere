using Guinevere;
using Guinevere.Timeline;

namespace Example05;

/// <summary>Draws the single toolbar row: transport, editing and view groups.</summary>
public static partial class Program
{
    static readonly Content[] TimeModeNames = ["24 fps", "30 fps", "60 fps", "29.97 fps", "Free time"];
    static readonly Content[] SpeedNames = ["0.5×", "1×", "1.5×", "2×"];
    static readonly double[] Speeds = [0.5, 1, 1.5, 2];
    static readonly Content[] FormatNames = ["Seconds", "Frames", "Timecode"];
    static readonly TimelineTimeFormat[] Formats =
        [TimelineTimeFormat.Seconds, TimelineTimeFormat.Frames, TimelineTimeFormat.Timecode];
    static int _speedIndex = 1;

    static void DrawToolbar(Gui gui)
    {
        using var toolbar = gui.StyledNode("timeline-demo-toolbar").ExpandWidth().Height(40).Padding(12, 0)
            .Direction(Axis.Horizontal).AlignContentY(0.5f).Gap(2).Enter();
        DrawTransportGroup(gui);
        Separator(gui, "edit");
        DrawEditGroup(gui);
        Separator(gui, "view");
        DrawViewGroup(gui);
    }

    static void DrawTransportGroup(Gui gui)
    {
        Tool(gui, DemoIcons.ToStart, "Stop and go to start (S)", "start",
            static () => HandleTransport(TimelineTransportRequest.Stop));
        Tool(gui, DemoIcons.PreviousFrame, "Previous frame (Left)", "previous-frame", static () => StepFrame(-1));
        var playing = Transport.IsPlaying;
        Tool(gui, playing ? DemoIcons.Pause : DemoIcons.Play, playing ? "Pause (Space)" : "Play (Space)", "transport",
            static () => HandleTransport(TimelineTransportRequest.PlayPause));
        Tool(gui, DemoIcons.NextFrame, "Next frame (Right)", "next-frame", static () => StepFrame(1));
        Tool(gui, DemoIcons.ToEnd, "Go to end", "end", GoToEnd);
        DrawPlaybackOptions(gui);
    }

    static void DrawPlaybackOptions(Gui gui)
    {
        Tool(gui, DemoIcons.Loop, "Loop playback", "loop", static () => Transport.Loop = !Transport.Loop,
            on: Transport.Loop);
        Choice(gui, SpeedNames, _speedIndex, "Playback speed", "playback-speed", 68, static speed =>
        {
            _speedIndex = speed;
            Transport.SetSpeed(Speeds[speed]);
        });
    }

    static void DrawEditGroup(Gui gui)
    {
        Tool(gui, DemoIcons.Undo, "Undo (Ctrl+Z)", "undo", Undo, enabled: CurveHistory.CanUndo);
        Tool(gui, DemoIcons.Redo, "Redo (Ctrl+Y)", "redo", Redo, enabled: CurveHistory.CanRedo);
        Tool(gui, DemoIcons.Split, "Split at playhead (Ctrl+B)", "split", static () => Canvas.SplitSelection());
        Tool(gui, DemoIcons.Duplicate, "Duplicate (Ctrl+D)", "duplicate",
            static () => Canvas.DuplicateSelection());
        Tool(gui, DemoIcons.Delete, "Delete selected clips and keys", "delete", DeleteSelection);
        Tool(gui, DemoIcons.AddMarker, "Add marker at playhead", "marker", AddMarker);
        DrawClipTools(gui);
    }

    static void DrawClipTools(Gui gui)
    {
        Tool(gui, DemoIcons.Group, "Group clips", "group-clips",
            static () => Canvas.GroupSelection(Guid.NewGuid()));
        Tool(gui, DemoIcons.Ungroup, "Ungroup clips", "ungroup-clips", static () => Canvas.UngroupSelection());
        var slip = Canvas.ClipTool == TimelineClipTool.Slip;
        Tool(gui, slip ? DemoIcons.Slip : DemoIcons.Move, slip ? "Slip tool (click for move)"
            : "Move tool (click for slip)", "clip-tool", static () => Canvas.ClipTool =
                Canvas.ClipTool == TimelineClipTool.Move ? TimelineClipTool.Slip : TimelineClipTool.Move, on: slip);
    }

    static void DrawViewGroup(Gui gui)
    {
        Choice(gui, TimeModeNames, _frameRateIndex, "Time mode", "time-mode", 100, SetTimeMode);
        Choice(gui, FormatNames, Array.IndexOf(Formats, Canvas.TimeFormat), "Time format", "time-format", 100,
            static format => Canvas.TimeFormat = Formats[format]);
        Tool(gui, DemoIcons.Grid, "Frame grid", "frame-grid",
            static () => Canvas.Viewport.ShowFrameGrid = !Canvas.Viewport.ShowFrameGrid,
            on: Canvas.Viewport.ShowFrameGrid);
        Tool(gui, DemoIcons.Stripes, "Row stripes", "row-style",
            static () => Canvas.AlternateTrackRows = !Canvas.AlternateTrackRows, on: Canvas.AlternateTrackRows);
        Tool(gui, DemoIcons.Borders, "Clip and row borders", "row-borders",
            static () => Canvas.ShowTrackBorders = !Canvas.ShowTrackBorders, on: Canvas.ShowTrackBorders);
        Tool(gui, DemoIcons.FitProject, "Fit project (F)", "fit-project", FitProject);
        Tool(gui, DemoIcons.FitSelection, "Fit selected clips (Shift+F)", "fit-selection",
            static () => Canvas.FitSelection(History.Document));
    }

    static void Tool(Gui gui, Icon icon, string tip, string id, Action action, bool on = false, bool enabled = true)
    {
        var button = gui.Button(icon.Labeled(tip), enabled: enabled, classes: on ? ["tool", "on"] : ["tool"], id: id);
        button.Width(28).Height(28);
        if (button.Clicked)
        {
            Queue(gui, action);
            Queue(gui, () => ReturnFocus(gui));
        }
        gui.Tooltip(button, tip, id: id + "-tip");
    }

    static void Choice(Gui gui, Content[] names, int current, string placeholder, string id, float width,
        Action<int> select)
    {
        var index = current;
        gui.Dropdown(names, ref index, placeholder: placeholder, id: id).Width(width).Height(28);
        if (index != current)
        {
            Queue(gui, () => select(index));
            Queue(gui, () => ReturnFocus(gui));
        }
    }

    // Shortcuts belong to the views, so a pointer press on the toolbar hands focus back.
    static void ReturnFocus(Gui gui)
    {
        if (_focusedView is { } view && gui.Focus.CurrentFocusReason != FocusReason.Keyboard)
        {
            gui.Focus.RequestFocus(view);
        }
    }

    static void Separator(Gui gui, string id)
    {
        using var key = gui.ItemKey(id);
        using var space = gui.Node(17, 20).Enter();
        using var line = gui.StyledNode("timeline-demo-separator").Width(1).Height(20).Absolute(8, 0).Enter();
    }
}
