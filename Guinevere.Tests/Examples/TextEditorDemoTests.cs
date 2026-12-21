using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Examples;

/// <summary>Checks the dockable Excalibur shader editor demo.</summary>
public class TextEditorDemoTests
{
    /// <summary>The demo renders the shader and publishes diagnostics and folding ranges.</summary>
    [Fact]
    public async Task PageEditsTheShaderAndLintsIt()
    {
        using var harness = new FrameHarness(900, 700);
        static void Draw(Gui gui) => Controls01.Program.TextEditorContent(gui);

        for (var i = 0; i < 40; i++)
        {
            harness.Frame(Draw, 0.1);
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        var editor = Controls01.Program.TextEditorDemoState!;
        Assert.Contains("sin(time * 2)", editor.Text);
        Assert.Equal("2", editor.Document.Buffer.GetText(editor.Diagnostics.Single().Start, 1));
        Assert.Contains(editor.FoldingRanges, static range => range.StartLine == 7);
        using var image = harness.Snapshot();
        using var pixmap = image.PeekPixels();
        Assert.Contains(pixmap.GetPixelSpan().ToArray().Chunk(4), static pixel => pixel[3] > 0);
        Assert.NotEmpty(harness.Gui.RootNode!.Children);
    }

    /// <summary>The demo's providers feed every language feature, and its host handlers act on the editor.</summary>
    [Fact]
    public async Task PageExercisesTheLanguageFeatures()
    {
        using var harness = new FrameHarness(900, 700);
        static void Draw(Gui gui) => Controls01.Program.TextEditorContent(gui);
        async Task Frames(int count)
        {
            for (var i = 0; i < count; i++)
            {
                harness.Frame(Draw, 0.1);
                await Task.Delay(5, TestContext.Current.CancellationToken);
            }
        }

        await Frames(40);
        var editor = Controls01.Program.TextEditorDemoState!;
        Assert.True(editor.InlayHints.Count > 0);
        Assert.Contains(editor.InlayHints, static hint => hint.Label == "radius:");
        Assert.NotEmpty(editor.CodeActions);

        var declaration = editor.Text.IndexOf("circle(", StringComparison.Ordinal);
        var usage = editor.Text.LastIndexOf("circle(", StringComparison.Ordinal);
        editor.RequestNavigation(NavigationKind.Definition, usage + 2);
        Assert.Equal(declaration, editor.Document.Primary.Caret);

        editor.Execute("rename");
        await Frames(10);
        Assert.NotNull(editor.Rename);
        editor.CommitRename("disc");
        Assert.DoesNotContain("circle", editor.Text);
        editor.Document.Undo();
        Assert.Contains("circle(", editor.Text);

        editor.Document.SetSelections([TextSelection.At(editor.Text.IndexOf("circle(uv", StringComparison.Ordinal) + 10)]);
        editor.Execute("triggerSignatureHelp");
        await Frames(10);
        Assert.Equal("float circle(vec2 point, float radius)", editor.SignatureHelp?.Signature.Label);
    }
}
