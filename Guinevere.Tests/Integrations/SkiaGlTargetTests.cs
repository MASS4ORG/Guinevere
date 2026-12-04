namespace Guinevere.Tests.Integrations;

public sealed class SkiaGlTargetTests
{
    [Fact]
    public void TryCreateReturnsNullWithoutTheGlEntryPoints()
    {
        Assert.Null(SkiaGlTarget.TryCreate(static _ => IntPtr.Zero));
    }

    [Fact]
    public void TryCreateReturnsNullWhenTheProcedureLookupFails()
    {
        Assert.Null(SkiaGlTarget.TryCreate(static _ => throw new DllNotFoundException("no GL library")));
    }
}
