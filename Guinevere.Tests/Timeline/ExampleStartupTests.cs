using System.Reflection;
using Example05;
using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks the example's first-frame initialization and repeated preview evaluation.</summary>
public sealed class ExampleStartupTests
{
    /// <summary>The native example draw path initializes curve sources before evaluating its first frame.</summary>
    [Fact]
    public void ExampleInitializesItsFirstAndFollowingFrames()
    {
        using var harness = new FrameHarness(1200, 800);
        harness.Frame(Program.UpdateFrame);
        harness.Frame(Program.UpdateFrame);
        harness.Frame(Program.UpdateFrame);
    }

    /// <summary>The complete workspace builds and renders its header, split panes and timeline controls.</summary>
    [Fact]
    public void ExampleDrawsCompleteWorkspaceAcrossBothPasses()
    {
        using var harness = new FrameHarness(1280, 900);
        harness.Frame(Program.Draw);
        harness.Frame(Program.Draw);
        harness.Frame(Program.Draw);
        Assert.NotEmpty(harness.Gui.RootNode!.Children);
    }

    /// <summary>Shortcuts work from the first frame and after a pointer press on a toolbar button.</summary>
    [Fact]
    public void ViewShortcutsSurviveToolbarClicks()
    {
        using var harness = new FrameHarness(1280, 900);
        for (var i = 0; i < 4; i++) { harness.Frame(Program.Draw); }
        PressSpace();
        Assert.True(Program.IsPlaying);
        PressSpace();
        Assert.False(Program.IsPlaying);
        harness.Click(Program.Draw, new(818, 60));
        harness.Frame(Program.Draw);
        harness.Frame(Program.Draw);
        PressSpace();
        Assert.True(Program.IsPlaying);
        PressSpace();
        harness.Click(Program.Draw, new(818, 60));

        void PressSpace()
        {
            harness.Input.PressKey(KeyboardKey.Space);
            harness.Frame(Program.Draw);
            harness.Input.ReleaseKey(KeyboardKey.Space);
            harness.Frame(Program.Draw);
        }
    }

    /// <summary>Switching palettes replaces the old theme and changes the rendered timeline colors.</summary>
    [Fact]
    public void DemoThemesReplaceTheTimelinePalette()
    {
        using var harness = new FrameHarness();
        DemoThemes.Apply(harness.Gui, 0);
        var graphite = harness.Gui.ResolveStyle("timeline-canvas").GetColor("background-color");
        DemoThemes.Apply(harness.Gui, 1);
        Assert.Equal(Color.ParseHex("#fffaf0"),
            harness.Gui.ResolveStyle("timeline-canvas").GetColor("background-color"));
        DemoThemes.Apply(harness.Gui, 2);
        Assert.Equal(Color.Black, harness.Gui.ResolveStyle("timeline-canvas").GetColor("background-color"));
        DemoThemes.Apply(harness.Gui, 0);
        Assert.Equal(graphite, harness.Gui.ResolveStyle("timeline-canvas").GetColor("background-color"));
    }

    /// <summary>A new frame rate moves clips and keys onto its frames; one undo restores them and the mode.</summary>
    [Fact]
    public void FrameRateChangeConformsContentAsOneUndoStep()
    {
        var canvas = Static<TimelineCanvas>("Canvas");
        var history = canvas.History!;
        var curves = Static<TimelineCurveEditorHistory>("CurveHistory");
        using var harness = new FrameHarness(1280, 900);
        harness.Frame(Program.Draw);
        Program.SetTimeMode(4);
        var offGrid = TimelineTime.FromSeconds(0.01);
        history.Execute(document => document with
        {
            Markers = document.Markers.Add(new TimelineMarker { Name = "Off grid", Time = offGrid })
        });
        var channel = curves.Channels[0];
        curves.ChangeKey(new(channel.Id, channel.Curve.Keys[1].Time),
            key => key with { Time = key.Time + offGrid });
        var authored = history.Document;
        var keys = curves.Channels;

        Program.SetTimeMode(0);

        Assert.Equal(new TimelineFrameRate(24), canvas.Viewport.FrameRate);
        Assert.Equal(TimelineTime.Zero, history.Document.Markers[^1].Time);
        Assert.Equal(TimelineTime.FromSeconds(2), curves.Channels[0].Curve.Keys[1].Time);
        history.Undo();
        Assert.False(canvas.Viewport.SnapToFrames);
        Assert.Same(authored, history.Document);
        Assert.Equal(keys, curves.Channels);
        history.Redo();
        Assert.True(canvas.Viewport.SnapToFrames);
        Assert.Equal(TimelineTime.FromSeconds(2), curves.Channels[0].Curve.Keys[1].Time);

        // Leave the shared demo state as it was found.
        for (var i = 0; i < 5; i++)
        {
            history.Undo();
        }
        Assert.True(canvas.Viewport.SnapToFrames);
        Assert.Equal(new TimelineFrameRate(30), canvas.Viewport.FrameRate);
    }

    /// <summary>Every theme keeps text readable and marker and row colors apart.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void EveryThemeKeepsTextReadable(int theme)
    {
        using var harness = new FrameHarness();
        DemoThemes.Apply(harness.Gui, theme);
        Color Value(string type, string property, params string[] modifiers) =>
            harness.Gui.ResolveStyle(type, modifiers: modifiers).GetColor(property)!.Value;
        void Readable(string ink, string[] inkModifiers, string paper, string[] paperModifiers)
        {
            var ratio = Contrast(Value(ink, "color", inkModifiers), Value(paper, "background-color", paperModifiers));
            Assert.True(ratio >= 4.5, $"{ink}:{string.Join(':', inkModifiers)} on {paper} is {ratio:0.00}");
        }

        foreach (var state in new[] { "", "alternate", "selected", "active", "overlap", "muted", "locked", "invalid" })
        {
            Readable("timeline-clip", [state], "timeline-clip", [state]);
        }
        foreach (var state in new[] { "", "selected", "hot", "active", "drop", "locked", "hidden" })
        {
            Readable("timeline-header", [state], "timeline-header", [state]);
        }
        foreach (var state in new[] { "", "selected" })
        {
            Readable("timeline-marker", [state], "timeline-ruler-background", []);
            Readable("timeline-region", [state], "timeline-region", [state]);
        }
        Readable("timeline-ruler-background", [], "timeline-ruler-background", []);
        Readable("timeline-timecode", [], "timeline-ruler-background", []);
        Readable("timeline-axis-label", [], "timeline-canvas", []);
        Readable("timeline-readout", [], "timeline-readout", []);
        Readable("timeline-track-toggle", [], "timeline-track-toggle", []);
        Readable("timeline-track-toggle", ["on"], "timeline-track-toggle", ["on"]);
        Readable("timeline-demo-muted", [], "timeline-demo", []);
        Readable("timeline-demo-status", [], "timeline-demo-status", []);
        Readable("tooltip", [], "tooltip", []);
        Assert.NotEqual(Value("timeline-marker", "background-color"),
            Value("timeline-ruler-background", "background-color"));
        Assert.NotEqual(Value("timeline-track-row", "background-color"),
            Value("timeline-track-row", "background-color", "alternate"));
    }

    static T Static<T>(string name) =>
        (T)typeof(Program).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

    static double Contrast(Color first, Color second)
    {
        var a = Luminance(first);
        var b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    static double Luminance(Color color)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }
}
