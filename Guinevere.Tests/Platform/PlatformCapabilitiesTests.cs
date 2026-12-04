namespace Guinevere.Tests.Platform;

public class PlatformCapabilitiesTests
{
    [Fact]
    public void GuiPublishesItsClockAndAssignedLegacyServices()
    {
        var gui = new Gui();
        var host = Substitute.For<IInputHandler, IWindowHandler>();

        gui.Input = host;
        gui.WindowHandler = (IWindowHandler)host;

        Assert.Same(gui.Time, gui.Platform.Require<ITimeCapability>());
        Assert.Same(host, gui.Platform.Require<IInputHandler>());
        Assert.Same(host, gui.Platform.Require<IClipboard>());
        Assert.Same((IWindowHandler)host, gui.Platform.Require<IWindowHandler>());
    }

    [Fact]
    public void OptionalCapabilityDiscoveryIsExplicit()
    {
        var platform = new PlatformCapabilities();

        Assert.False(platform.Supports<ICursorCapability>());
        Assert.False(platform.TryGet<ICursorCapability>(out var cursor));
        Assert.Null(cursor);
        var error = Assert.Throws<PlatformCapabilityException>(() => platform.Require<ICursorCapability>());
        Assert.Equal(typeof(ICursorCapability), error.CapabilityType);
    }

    [Fact]
    public void RegistrationReplacementAndRemovalHaveDeterministicOwnership()
    {
        var platform = new PlatformCapabilities();
        var first = Substitute.For<ICursorCapability>();
        var second = Substitute.For<ICursorCapability>();

        platform.Register(first);
        platform.Register(second);

        Assert.Same(second, platform.Require<ICursorCapability>());
        Assert.True(platform.Remove<ICursorCapability>());
        Assert.False(platform.Supports<ICursorCapability>());
    }

    [Fact]
    public void SharedConformanceChecksRequiredAndPublishedCapabilities()
    {
        var platform = new PlatformCapabilities();
        var host = Substitute.For<IInputHandler, IWindowHandler>();
        host.GetClipboardText().Returns(string.Empty);
        var display = Substitute.For<IDisplayCapability>();
        display.ScaleFactor.Returns(2f);
        display.LogicalSize.Returns(new Vector2(800, 600));
        display.FramebufferSize.Returns(new Vector2(1600, 1200));

        platform.Register(host)
            .Register<IClipboard>(host)
            .Register((IWindowHandler)host)
            .Register<ITimeCapability>(new Time())
            .Register(display);

        Assert.Empty(PlatformConformance.Validate(platform, requireRenderer: false));
    }

    [Fact]
    public void SharedConformanceReportsMissingServicesAndInvalidDpi()
    {
        var platform = new PlatformCapabilities();
        var display = Substitute.For<IDisplayCapability>();
        display.ScaleFactor.Returns(0f);
        display.LogicalSize.Returns(new Vector2(-1, 600));
        display.FramebufferSize.Returns(new Vector2(float.NaN, 1200));
        platform.Register(display);

        var failures = PlatformConformance.Validate(platform);

        Assert.Contains(failures, static failure => failure.Contains(nameof(IInputHandler)));
        Assert.Contains(failures, static failure => failure.Contains(nameof(ICanvasRenderer)));
        Assert.Contains(failures, static failure => failure.Contains(nameof(IDisplayCapability.ScaleFactor)));
        Assert.Contains(failures, static failure => failure.Contains(nameof(IDisplayCapability.LogicalSize)));
        Assert.Contains(failures, static failure => failure.Contains(nameof(IDisplayCapability.FramebufferSize)));
    }

    [Fact]
    public void SharedConformanceRejectsNonFinitePointerValues()
    {
        var platform = new PlatformCapabilities();
        var input = Substitute.For<IInputHandler>();
        input.MousePosition.Returns(new Vector2(float.NaN, 0));
        platform.Register<IInputHandler>(input);

        Assert.Contains("IInputHandler pointer values must be finite.", PlatformConformance.Validate(platform));
    }

    [Fact]
    public void SharedConformanceRejectsNullAndFailingClipboardReads()
    {
        var nullPlatform = new PlatformCapabilities();
        var nullClipboard = Substitute.For<IClipboard>();
        nullClipboard.GetClipboardText().Returns((string)null!);
        nullPlatform.Register<IClipboard>(nullClipboard);
        Assert.Contains("IClipboard.GetClipboardText must not return null.", PlatformConformance.Validate(nullPlatform));

        var throwingPlatform = new PlatformCapabilities();
        var throwingClipboard = Substitute.For<IClipboard>();
        throwingClipboard.GetClipboardText().Returns<string>(_ => throw new InvalidOperationException());
        throwingPlatform.Register<IClipboard>(throwingClipboard);
        Assert.Contains("IClipboard read failed: InvalidOperationException.", PlatformConformance.Validate(throwingPlatform));
    }

    [Fact]
    public void SharedConformanceRejectsNegativeTimeValues()
    {
        var platform = new PlatformCapabilities();
        var time = Substitute.For<ITimeCapability>();
        time.DeltaTime.Returns(-1f);
        platform.Register<ITimeCapability>(time);

        Assert.Contains("ITimeCapability values must be finite and non-negative.", PlatformConformance.Validate(platform));
    }

    [Fact]
    public void SharedConformanceRejectsUnknownCursorsAndVisibleLockedPointers()
    {
        var cursorPlatform = new PlatformCapabilities();
        var cursor = Substitute.For<ICursorCapability>();
        cursor.Cursor.Returns((PointerCursor)999);
        cursorPlatform.Register<ICursorCapability>(cursor);
        Assert.Contains("ICursorCapability returned an unknown cursor.", PlatformConformance.Validate(cursorPlatform));

        var pointerPlatform = new PlatformCapabilities();
        var pointer = Substitute.For<IPointerCapability>();
        pointer.Locked.Returns(true);
        pointer.Visible.Returns(true);
        pointerPlatform.Register<IPointerCapability>(pointer);
        Assert.Contains("IPointerCapability must hide a locked pointer.", PlatformConformance.Validate(pointerPlatform));
    }
}
