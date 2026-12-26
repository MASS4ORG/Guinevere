using Example05;
using Guinevere.Tests.Mocks;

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
}
