using Autoformers;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class PathValidationTests
{
    [Fact]
    public void RelativeValueIsResolvedAgainstALiteralParentFolder()
    {
        var seen = new List<string>();
        var field = Field(new Model { Item = "item.png" }, nameof(Model.Item), new FormOptions { PathExists = Record(seen) });

        Assert.Empty(field.Validate());
        Assert.Equal(Path.Combine("assets", "item.png"), Assert.Single(seen));
    }

    [Fact]
    public void RootedValueIsCheckedAsGivenAndIgnoresTheParent()
    {
        var seen = new List<string>();
        var rooted = Path.Combine(Path.GetTempPath(), "item.png");
        var field = Field(new Model { Item = rooted }, nameof(Model.Item), new FormOptions { PathExists = Record(seen) });

        Assert.Empty(field.Validate());
        Assert.Equal(rooted, Assert.Single(seen));
    }

    [Fact]
    public void MissingParentMemberFallsBackToTheWorkingDirectory()
    {
        var seen = new List<string>();
        var field = Field(new Model { Orphan = "item.png" }, nameof(Model.Orphan), new FormOptions { PathExists = Record(seen) });

        Assert.Empty(field.Validate());
        Assert.Equal(Path.Combine(Environment.CurrentDirectory, "item.png"), Assert.Single(seen));
    }

    [Fact]
    public void EmptyValueIsInvalidWithoutAskingTheHost()
    {
        var seen = new List<string>();
        var field = Field(new Model(), nameof(Model.Item), new FormOptions { PathExists = Record(seen) });

        Assert.Single(field.Validate());
        Assert.Empty(seen);
    }

    [Fact]
    public void WithoutAHostCallbackFoldersAndFilesAreCheckedOnDisk()
    {
        var folder = Field(new Model { Folder = Environment.CurrentDirectory }, nameof(Model.Folder));
        var file = Field(new Model { File = Environment.CurrentDirectory }, nameof(Model.File));

        Assert.Empty(folder.Validate());
        Assert.Single(file.Validate());
    }

    [Fact]
    public void ExtensionsFromAFieldReplaceTheAttributeListAndMissingMembersKeepIt()
    {
        var fromField = PathAttribute<FilePathAttribute>(nameof(Model.FromField));
        var fromMissing = PathAttribute<FilePathAttribute>(nameof(Model.FromMissing));

        Assert.True(PathDrawer.FileFilter(fromField, Field(new Model(), nameof(Model.FromField)))!.Matches("data.JSON"));
        Assert.False(PathDrawer.FileFilter(fromField, Field(new Model(), nameof(Model.FromField)))!.Matches("image.png"));
        Assert.True(PathDrawer.FileFilter(fromMissing, Field(new Model(), nameof(Model.FromMissing)))!.Matches("image.png"));
        Assert.False(PathDrawer.FileFilter(fromMissing, Field(new Model(), nameof(Model.FromMissing)))!.Matches("data.json"));
    }

    [Fact]
    public void ExtensionsFromAPublicFieldReplaceTheAttributeList()
    {
        var field = Field(new Model(), nameof(Model.FromPublicField));
        var attribute = PathAttribute<FilePathAttribute>(nameof(Model.FromPublicField));

        Assert.True(PathDrawer.FileFilter(attribute, field)!.Matches("scan.gif"));
        Assert.False(PathDrawer.FileFilter(attribute, field)!.Matches("scan.png"));
    }

    [Fact]
    public void ParentFolderReadsAFieldOfTheOwner()
    {
        var root = Path.Combine(Path.GetTempPath(), "root");
        var field = Field(new Model { ParentField = root }, nameof(Model.InFieldParent));

        Assert.Equal(root, PathDrawer.ResolveParent(field, PathAttribute<FilePathAttribute>(nameof(Model.InFieldParent))));
    }

    [Fact]
    public void ResolveParentKeepsLiteralFoldersAndReturnsNullForMissingMembers()
    {
        var literal = Field(new Model(), nameof(Model.Item));
        var missing = Field(new Model(), nameof(Model.Orphan));

        Assert.Equal("assets", PathDrawer.ResolveParent(literal, PathAttribute<FilePathAttribute>(nameof(Model.Item))));
        Assert.Null(PathDrawer.ResolveParent(missing, PathAttribute<FilePathAttribute>(nameof(Model.Orphan))));
    }

    [Fact]
    public void FolderSelectionIsStoredRelativeToItsParentWithBackslashes()
    {
        var root = Path.Combine(Path.GetTempPath(), "base");
        var model = new Model { Root = root };
        var field = Field(model, nameof(Model.Stored));

        PathDrawer.Request(field, FileDialogMode.SelectFolder, null,
                attribute: PathAttribute<FolderPathAttribute>(nameof(Model.Stored)))
            .OnComplete!(Path.Combine(root, "sub", "dir"));

        Assert.Equal("sub\\dir", model.Stored);
    }

    static T PathAttribute<T>(string member) where T : Attribute =>
        (T)Attribute.GetCustomAttribute(typeof(Model).GetProperty(member)!, typeof(T))!;

    static Func<string, bool, bool> Record(List<string> seen) => (path, _) =>
    {
        seen.Add(path);
        return true;
    };

    static FormField Field(object target, string name, FormOptions? options = null) =>
        FormField.ForMember(target.GetType().GetMember(name)[0], target, options);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Model
    {
        public string Root { get; set; } = "";
        public string[] Allowed { get; set; } = ["json"];

        [FolderPath(RequireExistingPath = true)]
        public string Folder { get; set; } = "";

        [FilePath(RequireExistingPath = true)]
        public string File { get; set; } = "";

        [FilePath(ParentFolder = "assets", RequireExistingPath = true)]
        public string Item { get; set; } = "";

        [FilePath(ParentFolder = "$Missing", RequireExistingPath = true)]
        public string Orphan { get; set; } = "";

        [FilePath("png", ExtensionsMember = nameof(Allowed))]
        public string FromField { get; set; } = "";

        [FilePath("png", ExtensionsMember = "NoSuchMember")]
        public string FromMissing { get; set; } = "";

        public string[] PublicExtensions = ["gif"];

        [FilePath("png", ExtensionsMember = nameof(PublicExtensions))]
        public string FromPublicField { get; set; } = "";

        public string ParentField = "";

        [FilePath(ParentFolder = "$ParentField")]
        public string InFieldParent { get; set; } = "";

        [FolderPath(ParentFolder = "$Root", AbsolutePath = false, UseBackslashes = true)]
        public string Stored { get; set; } = "";
    }
}
