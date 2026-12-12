using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class PathDrawerTests
{
    [Fact]
    public void FilePathNormalizesAndDeduplicatesSimpleExtensions()
    {
        Assert.NotNull(typeof(FilePathAttribute).GetConstructor(Type.EmptyTypes));
        var attribute = new FilePathAttribute(" png ", ".PNG", "jpg");

        Assert.Equal([".png", ".jpg"], attribute.Extensions);
        Assert.True(PathDrawer.FileFilter(attribute)!.Matches("photo.PNG"));
        Assert.False(PathDrawer.FileFilter(attribute)!.Matches("photo.png.backup"));
    }

    [Theory]
    [InlineData(".")]
    [InlineData("*.png")]
    [InlineData("tar.gz")]
    [InlineData("folder/png")]
    [InlineData("a\\b")]
    public void FilePathRejectsInvalidExtensionMetadata(string extension) =>
        Assert.Throws<ArgumentException>(() => new FilePathAttribute(extension));

    [Fact]
    public async Task FilePathFilterNarrowsListingAndRejectsUnsupportedSelection()
    {
        var fileSystem = new InMemoryFileDialogFileSystem().AddFile("photo.png").AddFile("notes.txt");
        var model = new Model();
        var field = FormField.ForMember(typeof(Model).GetMember(nameof(Model.File))[0], model);
        var request = PathDrawer.Request(field, FileDialogMode.OpenFile, fileSystem.Root,
            PathDrawer.FileFilter(new FilePathAttribute("png", "jpg")));
        var state = new FileDialogState(fileSystem);
        await state.OpenAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(["photo.png"], state.Browser.Entries.Select(static entry => entry.Name));
        state.Selected = new FileEntry(fileSystem.P("notes.txt"), "notes.txt", false, 1, DateTime.MinValue);
        await ControlsExtensions.ConfirmAsync(state);

        Assert.True(state.IsOpen);
        Assert.Contains(".png, .jpg", state.Message);
        Assert.Equal("original", model.File);

        state.Selected = Assert.Single(state.Browser.Entries);
        await ControlsExtensions.ConfirmAsync(state);
        Assert.False(state.IsOpen);
        Assert.Equal(fileSystem.P("photo.png"), model.File);
    }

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
