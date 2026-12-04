namespace Guinevere.Tests.Platform;

public sealed class LinuxAnnouncementTests
{
    [Fact]
    public void AnnouncementsNameTheElementOnlyWhenItHasADescription()
    {
        var frame = new Dictionary<string, AccessibilityElement>(StringComparer.Ordinal)
        {
            ["described"] = new("described", null, ControlRole.Button, "Save", "Save button", default, ControlVisualState.None),
            ["blank"] = new("blank", null, ControlRole.Button, "Save", "", default, ControlVisualState.None),
        };

        Assert.Equal("Saved. Save button", LinuxAccessibility.WithDescription("Saved", frame, "described"));
        Assert.Equal("Saved", LinuxAccessibility.WithDescription("Saved", frame, "blank"));
        Assert.Equal("Saved", LinuxAccessibility.WithDescription("Saved", frame, "missing"));
        Assert.Equal("Saved", LinuxAccessibility.WithDescription("Saved", frame, null));
    }
}
