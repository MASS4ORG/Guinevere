using System.Numerics;
using Guinevere;

namespace Example05;

/// <summary>Lays out the demonstration workspace: header, toolbar, resizable panes and status bar.</summary>
public static partial class Program
{
    const string Hint = "Drag empty space to select. Space plays, F fits, Shift+F fits the selection.";
    const float NoticeSeconds = 4;
    // Lines up with the track headers below it.
    const float InfoWidth = 200;
    static readonly Bitmap Badge = LoadBadge();
    // Each share is relative to the space left below the previous splitter.
    static float _previewShare = 0.21f;
    static float _timelineShare = 0.39f;
    static float _curveShare = 0.54f;
    static int _themeIndex;
    static bool _needsFit = true;
    static string _notice = Hint;
    static string? _shownNotice;
    static double _noticeAt;
    static string? _focusedView;

    static Program()
    {
        Canvas.ExactScrubRequested = Scrub;
        Canvas.TransportRequested = HandleTransport;
        Canvas.TrackColor = TrackColor;
        Canvas.AllowClipOverlap = false;
        Canvas.AlternateTrackRows = true;
        Canvas.ShowTrackBorders = true;
        Canvas.ShowHorizontalScrollbar = false;
        Canvas.Viewport.SnapToFrames = true;
        Canvas.EditRejected = Notify;
        CurveEditor.EditRejected = Notify;
        DopeSheet.EditRejected = Notify;
    }

    /// <summary>Draws the complete example through the same path used by the native host.</summary>
    public static void Draw(Gui gui)
    {
        if (gui.Pass == Pass.Pass1Build)
        {
            var actions = Pending.ToArray();
            Pending.Clear();
            foreach (var action in actions) { Apply(action); }
            ExpireNotice(gui);
        }
        DemoThemes.Apply(gui, _themeIndex);
        UpdateFrame(gui);
        using var root = gui.StyledNode("timeline-demo").Expand().Direction(Axis.Vertical).Enter();
        DrawHeader(gui);
        DrawToolbar(gui);
        DrawPanes(gui);
        Canvas.DrawHorizontalScrollbar(gui, id: "shared-time-scrollbar", additionalRange: _curveRange);
        DrawStatus(gui);
        if (gui.Pass == Pass.Pass2Render && !gui.Focus.HasAnyFocus) { gui.Focus.RequestFocus(_focusedView!); }
        if (_needsFit && gui.Pass == Pass.Pass2Render)
        {
            _needsFit = false;
            Queue(gui, FitProject);
        }
    }

    static void DrawPanes(Gui gui)
    {
        using var panes = gui.Node().Expand().Direction(Axis.Vertical).Enter();
        // Captured before the splitters so both panes of a split agree within a pass.
        var preview = _previewShare;
        using (gui.Node().ExpandWidth().ExpandHeight(preview).Enter()) { DrawPreview(gui); }
        gui.Splitter(ref _previewShare, Axis.Vertical, id: "preview-divider");
        _previewShare = Math.Clamp(_previewShare, 0.16f, 0.5f);
        using var editors = gui.Node().ExpandWidth().ExpandHeight(1 - preview).Direction(Axis.Vertical).Enter();
        var timeline = _timelineShare;
        using (gui.Node().ExpandWidth().ExpandHeight(timeline).Enter())
        {
            var view = Canvas.Draw(gui, History.Document, id: "timeline");
            _focusedView ??= view.Id;
            TrackFocus(gui, view);
        }
        gui.Splitter(ref _timelineShare, Axis.Vertical, id: "timeline-divider");
        _timelineShare = Math.Clamp(_timelineShare, 0.2f, 0.65f);
        using var curves = gui.Node().ExpandWidth().ExpandHeight(1 - timeline).Direction(Axis.Vertical).Enter();
        var curve = _curveShare;
        using (gui.Node().ExpandWidth().ExpandHeight(curve).Enter())
        {
            TrackFocus(gui, CurveEditor.Draw(gui, id: "curve-editor"));
        }
        gui.Splitter(ref _curveShare, Axis.Vertical, id: "curve-divider");
        _curveShare = Math.Clamp(_curveShare, 0.3f, 0.7f);
        using (gui.Node().ExpandWidth().ExpandHeight(1 - curve).Enter())
        {
            TrackFocus(gui, DopeSheet.Draw(gui, id: "dope-sheet"));
        }
    }

    static void TrackFocus(Gui gui, LayoutNode view)
    {
        if (gui.Focus.HasFocus(view.Id)) { _focusedView = view.Id; }
    }

    static void DrawHeader(Gui gui)
    {
        using var heading = gui.StyledNode("timeline-demo-header").ExpandWidth().Height(40).Padding(12, 0)
            .Direction(Axis.Horizontal).AlignContentY(0.5f).Gap(8).Enter();
        gui.Image(Badge, width: 26, height: 26);
        gui.DrawText("Guinevere · Timeline", 16);
        gui.Node().Expand();
        Choice(gui, [.. DemoThemes.Names], _themeIndex, "Theme", "theme", 144, static theme => _themeIndex = theme);
        using var rate = gui.Node(56, 16).AlignContent(1, 0.5f).Enter();
        gui.DrawText($"{gui.Time.SmoothFps:N0} FPS", 12);
    }

    static void DrawPreview(Gui gui)
    {
        using var row = gui.Node().Expand().Direction(Axis.Horizontal).Enter();
        using (gui.Node().Width(InfoWidth).ExpandHeight().Padding(12, 8).Direction(Axis.Vertical).Gap(5).Enter())
        {
            gui.SetClipped(true);
            gui.DrawText("Scene preview", 15);
            Property(gui, "Position", $"{Scene.Position.X:0}, {Scene.Position.Y:0}");
            Property(gui, "Scale", $"{Scene.Scale:0.00}×");
            Property(gui, "Rotation", $"{Scene.Rotation * 180 / Math.PI:0}°");
            Property(gui, "Activation", Scene.Active ? "Active" : "Hidden");
        }
        var stage = gui.StyledNode("timeline-demo-stage").Expand();
        using (stage.Enter())
        {
            gui.SetClipped(true);
            DrawScene(gui, stage.Rect);
        }
    }

    static void Property(Gui gui, string label, string value)
    {
        using var key = gui.ItemKey(label);
        using var row = gui.Node().ExpandWidth().Height(16).Direction(Axis.Horizontal).Enter();
        using (gui.StyledNode("timeline-demo-muted").Width(84).Height(16).AlignContentY(0.5f).Enter())
        {
            gui.DrawText(label, 13);
        }
        using (gui.Node().Width(92).Height(16).AlignContentY(0.5f).Enter())
        {
            gui.DrawText(value, 13);
        }
    }

    // Children of the stage carry the text so it is clipped to it.
    static void DrawScene(Gui gui, Rect area)
    {
        using var content = gui.Node(area.W, area.H).Absolute(0, 0).AlignContent(0.5f).Enter();
        if (!Scene.Active)
        {
            gui.DrawText("Object inactive", 16);
            return;
        }

        if (gui.Pass != Pass.Pass2Render)
        {
            return;
        }

        var palette = gui.ResolvePart("timeline-demo-stage");
        var ink = palette.GetColor("color") ?? Color.White;
        var stroke = palette.GetColor("stroke") ?? Color.CornflowerBlue;
        // The scene is authored for a 240 pixel stage and shrinks with a smaller one.
        var fit = Math.Min(1, area.H / 240);
        var center = new Vector2(area.X + area.W / 2, area.Y + area.H / 2) + Scene.Position * fit;
        var half = 38 * Scene.Scale * fit;
        var rotation = Matrix3x2.CreateRotation(Scene.Rotation);
        var corners = new[] { new Vector2(-half, -half), new Vector2(half, -half),
            new Vector2(half, half), new Vector2(-half, half) }
            .Select(point => Vector2.Transform(point, rotation) + center).ToArray();
        for (var i = 0; i < corners.Length; i++)
        {
            gui.DrawLine(corners[i], corners[(i + 1) % corners.Length], stroke, 4);
        }

        gui.DrawCircleFilled(center, 4, ink);
    }

    static void DrawStatus(Gui gui)
    {
        using var bar = gui.StyledNode("timeline-demo-status").ExpandWidth().Height(26).Padding(12, 0)
            .Direction(Axis.Horizontal).AlignContentY(0.5f).Gap(12).Enter();
        using (gui.Node().Expand().AlignContentY(0.5f).Enter())
        {
            gui.SetClipped(true);
            gui.DrawText(_notice, 12);
        }
        using (gui.Node(160, 26).AlignContent(1, 0.5f).Enter())
        {
            gui.DrawText($"{Count(Canvas.Selection.Count, "clip")} · {Count(KeySelection.Count, "key")}", 12);
        }
    }

    static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    static void Notify(string message)
    {
        _notice = message;
        _shownNotice = null;
    }

    static void ExpireNotice(Gui gui)
    {
        if (_notice != _shownNotice)
        {
            _shownNotice = _notice;
            _noticeAt = gui.Clock.Elapsed;
        }
        if (_notice == Hint)
        {
            return;
        }

        var left = _noticeAt + NoticeSeconds - gui.Clock.Elapsed;
        if (left <= 0)
        {
            _notice = Hint;
        }
        else
        {
            gui.RequestFrameIn(left);
        }
    }

    static Bitmap LoadBadge()
    {
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("GuinevereDemos.guinevere-badge.webp")
            ?? throw new InvalidOperationException("The embedded demo badge is missing.");
        return Bitmap.FromStream(stream);
    }
}
