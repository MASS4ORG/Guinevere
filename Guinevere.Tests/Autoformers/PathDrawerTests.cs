using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class PathDrawerTests
{
    [Theory]
    [InlineData(false, false, FileDialogMode.OpenFile)]
    [InlineData(true, false, FileDialogMode.OpenFile)]
    [InlineData(false, true, FileDialogMode.SelectFolder)]
    [InlineData(true, true, FileDialogMode.SelectFolder)]
    public void BothFormPathsBrowseAndKeepCancellationAndSelection(bool editorOnly, bool folder, FileDialogMode mode)
    {
        using var harness = new FrameHarness(1000, 700);
        var model = new Model();
        var name = folder ? nameof(Model.Folder) : nameof(Model.File);
        var field = FormField.ForMember(typeof(Model).GetMember(name)[0], model);
        void Draw(Gui gui)
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                if (editorOnly) { gui.FormFieldEditor(field, "field"); }
                else { gui.FormField(field, "field"); }
            }
        }

        harness.Frame(Draw);
        var button = Walk(harness.Gui.RootNode!).Single(node => node.Id == "field/browse");
        harness.Click(Draw, FrameHarness.Center(button));
        harness.Frame(Draw);
        var dialog = PathDrawer.State(harness.Gui, "field")!;
        Assert.Equal(mode, dialog.Request!.Mode);
        dialog.Close(null);
        Assert.Equal("original", field.GetValue());
        dialog.Open(PathDrawer.Request(field, mode, "original"));
        dialog.Close("/chosen path");
        Assert.Equal("/chosen path", field.GetValue());
        Assert.True(field.SetValue("relative / typed path"));
        Assert.Equal("relative / typed path", field.GetValue());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadOnlyFieldsHaveNoBrowseButton(bool editorOnly)
    {
        using var harness = new FrameHarness();
        var model = new Model();
        var field = FormField.ForMember(typeof(Model).GetMember(nameof(Model.Folder))[0], model,
            new FormOptions { ReadOnly = true });
        void Draw(Gui gui)
        {
            if (editorOnly) { gui.FormFieldEditor(field, "field"); }
            else { gui.FormField(field, "field"); }
        }

        harness.Frame(Draw);
        Assert.DoesNotContain(Walk(harness.Gui.RootNode!), node => node.Id == "field/browse");
        PathDrawer.Request(field, FileDialogMode.SelectFolder, null).OnComplete!("/ignored");
        Assert.Equal("original", model.Folder);
    }

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    sealed class Model
    {
        [FilePath] public string File { get; set; } = "original";
        [FolderPath] public string Folder { get; set; } = "original";
    }
}
