namespace Guinevere.Tests.Controls.Behavior;

/// <summary>Covers the toast queue and timing model without any Excalibur control.</summary>
public class ToastQueueTests
{
    [Fact]
    public void EnqueueStampsTheEntryAgainstTheClock()
    {
        var h = new BehaviorHarness();
        h.Frame(static _ => { }, seconds: 2f);
        var queue = new ToastQueue<string>();

        var entry = queue.Enqueue(h.Gui, "Saved", 3f);

        Assert.Equal("Saved", entry.Payload);
        Assert.Equal(h.Gui.Clock.Elapsed, entry.SpawnedAt, 0.001f);
        Assert.Equal(h.Gui.Clock.Elapsed + 3f, entry.ExpiresAt, 0.001f);
        Assert.Equal(1, queue.Count);
    }

    [Fact]
    public void TheBuildPassCapturesTheVisibleSetAndTheRenderPassKeepsIt()
    {
        var h = new BehaviorHarness();
        var queue = new ToastQueue<string>();
        queue.Enqueue(h.Gui, "One", 10f);

        h.Frame(g =>
        {
            queue.Update(g);
            if (g.Pass == Pass.Pass1Build)
            {
                queue.Enqueue(g, "Two", 10f);
            }
        });

        Assert.Equal(["One"], queue.Visible.Select(static e => e.Payload));
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void ExpiredToastsArePrunedOnTheNextBuildPass()
    {
        var h = new BehaviorHarness();
        var queue = new ToastQueue<string>();
        queue.Enqueue(h.Gui, "Short", 1f);
        queue.Enqueue(h.Gui, "Long", 10f);

        h.Frame(queue.Update, seconds: 2f);

        Assert.Equal(["Long"], queue.Visible.Select(static e => e.Payload));
        Assert.Equal(1, queue.Count);
    }

    [Fact]
    public void DismissRemovesOneToastAndClearRemovesTheRest()
    {
        var h = new BehaviorHarness();
        var queue = new ToastQueue<string>();
        var first = queue.Enqueue(h.Gui, "One", 10f);
        queue.Enqueue(h.Gui, "Two", 10f);

        Assert.True(queue.Dismiss(first));
        Assert.False(queue.Dismiss(first));
        Assert.Equal(1, queue.Count);

        queue.Clear();
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void OpacityFadesInHoldsAndFadesOut()
    {
        var entry = new ToastEntry<int>(1, 0f, 10f);

        Assert.Equal(0.5f, entry.Opacity(0.075f, 0.15f, 0.35f), 0.001f);
        Assert.Equal(1f, entry.Opacity(5f, 0.15f, 0.35f), 0.001f);
        Assert.Equal(0.5f, entry.Opacity(9.825f, 0.15f, 0.35f), 0.001f);
        Assert.Equal(0f, entry.Opacity(11f, 0.15f, 0.35f), 0.001f);
    }

    [Fact]
    public void FadingToastsRequestAFrameAndSteadyOnesRequestTheFadeOut()
    {
        var entry = new ToastEntry<int>(1, 0f, 10f);
        var fading = new BehaviorHarness();
        var steady = new BehaviorHarness();

        fading.Frame(g => entry.RequestFrames(g, 0.05f, 0.15f, 0.35f));
        steady.Frame(g => entry.RequestFrames(g, 5f, 0.15f, 0.35f));

        Assert.Equal(0, fading.Gui.FrameWaitSeconds);
        Assert.InRange(steady.Gui.FrameWaitSeconds, 4.6, 4.7);
    }

    [Fact]
    public void ToastsInTheirFadeOutRequestFrames()
    {
        var entry = new ToastEntry<int>(1, 0f, 10f);
        var h = new BehaviorHarness();

        h.Frame(g => entry.RequestFrames(g, 9.9f, 0.15f, 0.35f));

        Assert.Equal(0, h.Gui.FrameWaitSeconds);
    }
}
