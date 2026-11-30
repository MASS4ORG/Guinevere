using System.Reflection;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Examples;

public class TableHangProbeTests(ITestOutputHelper output)
{
    [Fact]
    public void GalleryHoverSweepWithTable()
    {
        var last = "";
        var task = Task.Run(() =>
        {
            using var harness = new FrameHarness(1400, 900);
            var field = typeof(Controls01.Program).GetField("_scrollDemo",
                BindingFlags.NonPublic | BindingFlags.Static)!;
            field.SetValue(null, 0);
            for (var i = 0; i < 5; i++)
            {
                harness.Frame(Controls01.Program.Draw);
            }

            field.SetValue(null, 3);
            for (var y = 5; y < 900; y += 30)
            {
                for (var x = 5; x < 1400; x += 40)
                {
                    last = $"hover {x},{y}";
                    harness.Input.MoveTo(new Vector2(x, y));
                    harness.Frame(Controls01.Program.Draw);
                }
            }

            for (var y = 600; y < 900; y += 20)
            {
                for (var x = 250; x < 1400; x += 60)
                {
                    last = $"click {x},{y}";
                    harness.Click(Controls01.Program.Draw, new Vector2(x, y));
                }
            }
        }, TestContext.Current.CancellationToken);

        var finished = task.Wait(TimeSpan.FromSeconds(90), TestContext.Current.CancellationToken);
        output.WriteLine($"finished={finished} last={last}");
        Assert.True(finished, last);
    }
}
