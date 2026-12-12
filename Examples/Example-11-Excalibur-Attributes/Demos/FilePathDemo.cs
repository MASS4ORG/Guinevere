using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates extension filtering in the file picker and unrestricted manual path entry.</summary>
public sealed class FilePathDemo
{
    /// <summary>The picker lists and accepts PNG and JPEG files; the text remains freely editable.</summary>
    [FilePath("png", ".jpg", ".jpeg")]
    public string Image { get; set; } = "assets/portrait.png";

    /// <summary>Without extensions, the picker shows every file.</summary>
    [FilePath]
    public string AnyFile { get; set; } = "assets/readme.txt";

    /// <summary>A folder picker, with no file extension filter.</summary>
    [FolderPath]
    public string Folder { get; set; } = "assets";
}
