using Guinevere;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Example05;

/// <summary>Provides the timeline demonstration workspace and its commands.</summary>
public static partial class Program
{
    static readonly List<Action> Pending = [];
    static readonly Bitmap Badge = LoadBadge();
    static readonly TimelineFrameRate?[] TimeModes = [new(24), new(30), new(60), new(30000, 1001), null];
    static readonly Content[] TimeModeNames = ["24 fps", "30 fps", "60 fps", "29.97 fps", "Free time"];
    static readonly Content[] SpeedNames = ["0.5×", "1×", "1.5×", "2×"];
    static readonly double[] Speeds = [0.5, 1, 1.5, 2];
    static float _previewFraction = 0.28f;
    static int _frameRateIndex = 1;
    static int _speedIndex = 1;
    static int _themeIndex;
    static bool _needsFit = true;
    static string _notice = "Drag empty space to select. F fits the focused view. Shift+F fits its selection.";

    static Program()
    {
        Canvas.ExactScrubRequested = Scrub;
        Canvas.TransportRequested = HandleTransport;
        Canvas.AllowClipOverlap = false;
        Canvas.AlternateTrackRows = true;
        Canvas.ShowTrackBorders = true;
        Canvas.ShowHorizontalScrollbar = false;
        Canvas.Viewport.SnapToFrames = true;
        Canvas.EditRejected = static message => _notice = message;
        CurveEditor.EditRejected = static message => _notice = message;
        DopeSheet.EditRejected = static message => _notice = message;
    }

    /// <summary>Draws the complete example through the same path used by the native host.</summary>
    public static void Draw(Gui gui)
    {
        if (gui.Pass == Pass.Pass1Build)
        {
            var actions = Pending.ToArray();
            Pending.Clear();
            foreach (var action in actions) { Apply(action); }
        }
        DemoThemes.Apply(gui, _themeIndex);
        UpdateFrame(gui);
        using var root = gui.StyledNode("timeline-demo").Expand().Direction(Axis.Vertical).Enter();
        DrawHeader(gui);
        DrawTransportBar(gui);
        DrawViewBar(gui);
        using (gui.Node().Expand().Direction(Axis.Vertical).Enter())
        {
            var fraction = _previewFraction;
            using (gui.Node().ExpandWidth().ExpandHeight(fraction).Direction(Axis.Horizontal).Gap(16).Enter())
            {
                using (gui.Node().Width(220).ExpandHeight().Padding(12).Direction(Axis.Vertical).Enter())
                {
                    gui.DrawText("Scene preview", 18);
                    gui.DrawText("Position  " + Format(Scene.Position), 14);
                    gui.DrawText($"Scale      {Scene.Scale:0.00}×", 14);
                    gui.DrawText($"Rotation   {Scene.Rotation * 180 / Math.PI:0}°", 14);
                    gui.DrawText(Scene.Active ? "Activation  active" : "Activation  hidden", 14);
                }
                var stage = gui.Node().Expand();
                using (stage.Enter()) { DrawScene(gui, stage.Rect); }
            }
            gui.Splitter(ref _previewFraction, Axis.Vertical, min: 0.12f, id: "preview-divider");
            using (gui.Node().ExpandWidth().ExpandHeight(1 - fraction).Direction(Axis.Vertical).Enter())
            {
                using (gui.Node().Expand().Enter()) { Canvas.Draw(gui, History.Document, id: "timeline"); }
                using (gui.Node().Height(150).Enter()) { CurveEditor.Draw(gui, id: "curve-editor"); }
                using (gui.Node().Height(112).Enter()) { DopeSheet.Draw(gui, id: "dope-sheet"); }
                Canvas.DrawHorizontalScrollbar(gui, id: "shared-time-scrollbar", additionalRange: _curveRange);
            }
        }
        using (gui.StyledNode("timeline-demo-muted").Height(24).Padding(12, 0).Enter())
        {
            gui.DrawText(_notice, 12);
        }
        if (_needsFit && gui.Pass == Pass.Pass2Render)
        {
            Pending.Add(FitProject);
            _needsFit = false;
            gui.RequestFrame();
        }
    }

    static void DrawHeader(Gui gui)
    {
        using var heading = gui.StyledNode("timeline-demo-header").Height(40).Padding(12, 0).Direction(Axis.Horizontal)
            .AlignContentY(0.5f).Gap(8).Enter();
        gui.Image(Badge, width: 26, height: 26);
        gui.DrawText("Guinevere · Timeline", 16);
        gui.Node().Expand();
        var theme = _themeIndex;
        gui.Dropdown(DemoThemes.Names, ref theme, placeholder: "Theme", id: "theme").Width(144).Height(28);
        if (theme != _themeIndex)
        {
            Pending.Add(() => _themeIndex = theme);
            gui.RequestFrame();
        }
        gui.DrawText($"{gui.Time.SmoothFps:N0} FPS", 12);
    }

    static void DrawTransportBar(Gui gui)
    {
        using var toolbar = gui.Node().Height(36).Padding(12, 0).Direction(Axis.Horizontal)
            .AlignContentY(0.5f).Gap(3).Enter();
        DrawPlaybackControls(gui);
        DrawClipCommands(gui);
        Command(gui, "Marker", "marker", AddMarker);
        gui.DrawText($"{_playhead.TotalSeconds:0.00} s", 14);
    }

    static void DrawPlaybackControls(Gui gui)
    {
        Command(gui, Transport.IsPlaying ? "Pause" : "Play", "transport", static () =>
            HandleTransport(TimelineTransportRequest.PlayPause));
        Command(gui, "Start", "start", static () => HandleTransport(TimelineTransportRequest.Stop));
        var speed = _speedIndex;
        gui.Dropdown(SpeedNames, ref speed, placeholder: "Playback speed", id: "playback-speed").Width(78)
            .Height(30);
        if (speed != _speedIndex)
        {
            _speedIndex = speed;
            Transport.SetSpeed(Speeds[speed]);
        }
    }

    static void DrawClipCommands(Gui gui)
    {
        Command(gui, "Undo", "undo", static () => { History.Undo(); ClearSelections(); });
        Command(gui, "Redo", "redo", static () => { History.Redo(); ClearSelections(); });
        Command(gui, "Copy", "copy", static () => Canvas.CopySelection());
        Command(gui, "Paste", "paste", static () => Canvas.PasteSelection());
        Command(gui, "Split", "split", static () => Canvas.SplitSelection());
        Command(gui, "Duplicate", "duplicate", static () => Canvas.DuplicateSelection(), 86);
        Command(gui, "Delete", "delete", DeleteClips);
    }

    static void DeleteClips()
    {
        History.Execute(static document => TimelineEdits.Delete(document, Canvas.Selection));
        Canvas.Selection.Clear();
    }

    static void AddMarker() => History.Execute(static document => document with
    {
        Markers = document.Markers.Add(new TimelineMarker
        {
            Name = $"Marker {document.Markers.Length + 1}",
            Time = Canvas.Viewport.Quantize(_playhead)
        })
    });

    static void DrawViewBar(Gui gui)
    {
        using var toolbar = gui.Node().Height(36).Padding(12, 0).Direction(Axis.Horizontal)
            .AlignContentY(0.5f).Gap(3).Enter();
        DrawTimeControls(gui);
        Command(gui, "Fit project", "fit-project", FitProject, 95);
        Command(gui, "Fit selection", "fit-selection", static () => Canvas.FitSelection(History.Document), 106);
        DrawTrackControls(gui);
    }

    static void DrawTimeControls(Gui gui)
    {
        var mode = _frameRateIndex;
        gui.Dropdown(TimeModeNames, ref mode, placeholder: "Time mode", id: "time-mode").Width(102).Height(30);
        if (mode != _frameRateIndex)
        {
            _frameRateIndex = mode;
            Canvas.Viewport.SnapToFrames = TimeModes[mode].HasValue;
            if (TimeModes[mode] is { } rate)
            {
                Canvas.Viewport.FrameRate = rate;
            }
        }
        Command(gui, Canvas.Viewport.ShowFrameGrid ? "Grid: on" : "Grid: off", "frame-grid", static () =>
            Canvas.Viewport.ShowFrameGrid = !Canvas.Viewport.ShowFrameGrid, 85);
        Command(gui, Canvas.TimeFormat == TimelineTimeFormat.Seconds ? "Seconds" : "Timecode", "time-format",
            static () => Canvas.TimeFormat = Canvas.TimeFormat == TimelineTimeFormat.Seconds
                ? TimelineTimeFormat.Timecode : TimelineTimeFormat.Seconds, 90);
    }

    static void DrawTrackControls(Gui gui)
    {
        Command(gui, Canvas.ClipTool == TimelineClipTool.Slip ? "Slip tool" : "Move tool", "clip-tool", static () =>
            Canvas.ClipTool = Canvas.ClipTool == TimelineClipTool.Move ? TimelineClipTool.Slip : TimelineClipTool.Move,
            92);
        Command(gui, "Stripes", "row-style", static () => Canvas.AlternateTrackRows = !Canvas.AlternateTrackRows);
        Command(gui, "Borders", "row-borders", static () => Canvas.ShowTrackBorders = !Canvas.ShowTrackBorders);
        Command(gui, "Group", "group-clips", static () => Canvas.GroupSelection(Guid.NewGuid()));
        Command(gui, "Ungroup", "ungroup-clips", static () => Canvas.UngroupSelection(), 82);
    }

    static void Command(Gui gui, string label, string id, Action action, float width = 70)
    {
        if (!gui.Button(label, id: id).Width(width).Clicked) { return; }
        Pending.Add(action);
        gui.RequestFrame();
    }

    static void Apply(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException)
        {
            _notice = error.Message;
        }
    }

    static void FitProject()
    {
        UpdateProjectBounds();
        CurveEditor.Frame();
        Canvas.Fit(History.Document, _curveRange);
        Canvas.Viewport.VerticalOffset = 0;
    }

    static void ClearSelections()
    {
        Canvas.Selection.Clear();
        KeySelection.Clear();
    }

    static Bitmap LoadBadge()
    {
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("GuinevereDemos.guinevere-badge.png")
            ?? throw new InvalidOperationException("The embedded demo badge is missing.");
        return Bitmap.FromStream(stream);
    }
}
