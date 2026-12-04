using System.Runtime.CompilerServices;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests;

/// <summary>Checks frame requests: pending state, timed requests, cross-thread wake-ups and automatic requests.</summary>
public class GuiFrameRequestsTests
{
    /// <summary>A request stays pending until the next frame starts, which serves it.</summary>
    [Fact]
    public void RequestFrameIsServedByTheNextFrame()
    {
        using var harness = new FrameHarness();
        Assert.Equal(double.PositiveInfinity, harness.Gui.FrameWaitSeconds);

        harness.Gui.RequestFrame();
        Assert.Equal(0, harness.Gui.FrameWaitSeconds);

        harness.Frame(static _ => { });
        Assert.Equal(double.PositiveInfinity, harness.Gui.FrameWaitSeconds);

        harness.Frame(static gui => gui.RequestFrame());
        Assert.Equal(0, harness.Gui.FrameWaitSeconds);
    }

    /// <summary>
    /// The earliest timed request wins, survives frames until due, and is dropped once a frame passes it; later
    /// timers are re-requested by the controls that frame builds.
    /// </summary>
    [Fact]
    public void RequestFrameInKeepsTheEarliestDeadline()
    {
        using var harness = new FrameHarness();
        var gui = harness.Gui;

        gui.RequestFrameIn(10);
        Assert.InRange(gui.FrameWaitSeconds, 9, 10);
        gui.RequestFrameIn(1);
        gui.RequestFrameIn(5);
        Assert.InRange(gui.FrameWaitSeconds, 0.5, 1);

        harness.Frame(static _ => { });
        Assert.InRange(gui.FrameWaitSeconds, 0.5, 1);

        gui.RequestFrameIn(0.001);
        Thread.Sleep(5);
        Assert.Equal(0, gui.FrameWaitSeconds);
        harness.Frame(static _ => { });
        Assert.Equal(double.PositiveInfinity, gui.FrameWaitSeconds);

        gui.RequestFrameIn(0);
        Assert.Equal(0, gui.FrameWaitSeconds);
        gui.RequestFrameIn(double.NaN);
        Assert.Equal(0, gui.FrameWaitSeconds);
    }

    /// <summary>Requests from the frame thread do not wake the host; requests from other threads do.</summary>
    [Fact]
    public void RequestsFromOtherThreadsWakeTheHost()
    {
        using var harness = new FrameHarness();
        var frameGui = harness.Gui;
        var wakes = 0;
        harness.Gui.WakeHost = () => Interlocked.Increment(ref wakes);
        harness.Frame(gui => gui.RequestFrame());
        harness.Gui.RequestFrameIn(1);
        Assert.Equal(0, wakes);

        OnOtherThread(() => frameGui.RequestFrame());
        OnOtherThread(() => frameGui.RequestFrameIn(0.5));
        OnOtherThread(() => frameGui.RequestFrameIn(2));
        Assert.Equal(2, wakes);
    }

    static void OnOtherThread(Action action)
    {
        var thread = new Thread(() => action());
        thread.Start();
        thread.Join();
    }

    /// <summary>Springs, tweens and boolean animations request frames while moving and stop once settled.</summary>
    [Fact]
    public void AnimationsRequestFramesUntilSettled()
    {
        using var harness = new FrameHarness();
        var target = new StrongBox<float>(0f);
        void Draw(Gui gui)
        {
            gui.Smoothdamp(target.Value);
            gui.AnimateFloat(target.Value, 0.1f);
            gui.AnimateBool01(target.Value > 0f, 0.1f, Easing.Linear);
        }

        harness.Frame(Draw);
        Assert.Equal(double.PositiveInfinity, harness.Gui.FrameWaitSeconds);

        target.Value = 10f;
        harness.Frame(Draw);
        Assert.Equal(0, harness.Gui.FrameWaitSeconds);

        for (var i = 0; i < 120; i++)
        {
            harness.Frame(Draw);
        }

        Assert.Equal(double.PositiveInfinity, harness.Gui.FrameWaitSeconds);
    }

    /// <summary>A frame after a long idle wait does not make a spring jump past the motion the input just started.</summary>
    [Fact]
    public void SmoothdampAfterIdleWaitStillAnimates()
    {
        using var harness = new FrameHarness();
        var target = new StrongBox<float>(0f);
        var value = 0f;
        void Draw(Gui gui) => value = gui.Smoothdamp(target.Value);

        harness.Frame(Draw);
        target.Value = 10f;
        harness.Frame(Draw, deltaTime: 2.0);
        Assert.InRange(value, 0.1f, 9.9f);
    }
}
