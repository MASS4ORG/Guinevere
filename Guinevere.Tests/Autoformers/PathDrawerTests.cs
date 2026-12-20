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

    [Fact]
    public void PathMetadataResolvesDynamicParentAndStoresRelativeForwardSlashes()
    {
        var model = new Model { DynamicParent = Path.GetTempPath() };
        var member = typeof(Model).GetMember(nameof(Model.RelativeFile))[0];
        var field = FormField.ForMember(member, model);
        var attribute = (FilePathAttribute)Attribute.GetCustomAttribute(member, typeof(FilePathAttribute))!;
        var request = PathDrawer.Request(field, FileDialogMode.OpenFile, null, attribute: attribute);
        var selected = Path.Combine(model.DynamicParent, "nested", "item.png");

        request.OnComplete!(selected);

        Assert.Equal("nested/item.png", model.RelativeFile);
        Assert.Equal(model.DynamicParent, PathDrawer.ResolveParent(field, attribute));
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
        Assert.Equal(fileSystem.P("photo.png").Replace('\\', '/'), model.File);
    }

    [Fact]
    public void RequireExistingPathValidatesFilesFoldersAndCollectionEntriesThroughHostFileSystem()
    {
        var fileSystem = new InMemoryFileDialogFileSystem().AddFile("existing.txt").AddDirectory("folder");
        var model = new ExistingPaths
        {
            File = fileSystem.P("existing.txt"),
            Folder = fileSystem.P("folder"),
            Files = [fileSystem.P("missing.txt")]
        };
        var options = new FormOptions
        {
            PathExists = (path, folder) => path == fileSystem.P(folder ? "folder" : "existing.txt"),
        };

        var file = FormField.ForMember(typeof(ExistingPaths).GetProperty(nameof(ExistingPaths.File))!, model, options);
        var folder = FormField.ForMember(typeof(ExistingPaths).GetProperty(nameof(ExistingPaths.Folder))!, model, options);
        var files = FormField.ForMember(typeof(ExistingPaths).GetProperty(nameof(ExistingPaths.Files))!, model, options);
        Assert.Empty(file.Validate());
        Assert.Empty(folder.Validate());
        Assert.Contains("must exist", Assert.Single(CollectionField.TryCreate(files)!.Entries()[0].Validate()).Message);
    }

    [Fact]
    public void RequiredPathsResolveParentFieldsAndProperties()
    {
        var model = new ParentPaths
        {
            RootField = Path.Combine(Path.GetTempPath(), "field"),
            RootProperty = Path.Combine(Path.GetTempPath(), "property")
        };
        var validField = Path.Combine(model.RootField, "ok");
        var validProperty = Path.Combine(model.RootProperty, "ok");
        var options = new FormOptions { PathExists = (path, _) => path == validField || path == validProperty };
        var field = FormField.ForMember(typeof(ParentPaths).GetProperty(nameof(ParentPaths.FromField))!, model, options);
        var property = FormField.ForMember(typeof(ParentPaths).GetProperty(nameof(ParentPaths.FromProperty))!, model, options);

        Assert.Empty(field.Validate());
        Assert.Empty(property.Validate());
        model.RootField = Path.Combine(Path.GetTempPath(), "other");
        Assert.Single(field.Validate());
    }

    [Fact]
    public void FilePathOnACollectionAddsPickersToItsEntries()
    {
        using var harness = new FrameHarness(800, 600);
        var target = new ExistingPaths { Files = ["one.txt"] };
        var field = FormField.ForMember(typeof(ExistingPaths).GetProperty(nameof(ExistingPaths.Files))!, target);
        var context = new FormRenderContext();

        harness.Frame(gui => gui.FormField(field, "files", context));

        Assert.Contains(Walk(harness.Gui.RootNode!), static node => node.Id?.EndsWith("/browse", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void FilePathFilterReadsDynamicExtensionsFromOwner()
    {
        var model = new Model { AllowedExtensions = ["json"] };
        var member = typeof(Model).GetProperty(nameof(Model.DynamicFile))!;
        var field = FormField.ForMember(member, model);
        var attribute = (FilePathAttribute)Attribute.GetCustomAttribute(member, typeof(FilePathAttribute))!;

        Assert.True(PathDrawer.FileFilter(attribute, field)!.Matches("data.JSON"));
        Assert.False(PathDrawer.FileFilter(attribute, field)!.Matches("data.txt"));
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
        public string[] AllowedExtensions { get; set; } = [];
        public string DynamicParent { get; set; } = "";
        [FilePath] public string File { get; set; } = "original";
        [FolderPath] public string Folder { get; set; } = "original";
        [FilePath(ParentFolder = "$DynamicParent", AbsolutePath = false)]
        public string RelativeFile { get; set; } = "";
        [FilePath(ExtensionsMember = nameof(AllowedExtensions))]
        public string DynamicFile { get; set; } = "";
    }

    sealed class ExistingPaths
    {
        [FilePath(RequireExistingPath = true)] public string File { get; set; } = "";
        [FolderPath(RequireExistingPath = true)] public string Folder { get; set; } = "";
        [FilePath(RequireExistingPath = true)] public List<string> Files { get; set; } = [];
    }

    sealed class ParentPaths
    {
        public string RootField = "";
        public string RootProperty { get; set; } = "";
        [FilePath(ParentFolder = "$RootField", RequireExistingPath = true)] public string FromField { get; set; } = "ok";
        [FilePath(ParentFolder = "$RootProperty", RequireExistingPath = true)] public string FromProperty { get; set; } = "ok";
    }
}
