using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

// [Title] draws a heading, optional subtitle and line above a member.
/// <summary>Demonstrates headings and subtitles in the generated form.</summary>
public sealed class TitleDemo
{
    /// <summary>Volume grouped under the audio heading.</summary>
    [Title("Audio", "How the game sounds")] public float Volume { get; set; } = 0.8f;

    /// <summary>Whether subtitles are enabled.</summary>
    public bool Subtitles { get; set; } = true;

    /// <summary>Control sensitivity grouped under a plain controls heading.</summary>
    [Title("Controls", bold: false, horizontalLine: false)] public float Sensitivity { get; set; } = 1;

    /// <summary>A centered heading.</summary>
    [Title("Video", "Display options", TitleAlignments.Centered)] public bool Fullscreen { get; set; }

    /// <summary>A split heading with the subtitle at the right edge.</summary>
    [Title("Network", "Online play", TitleAlignments.Split)] public int Port { get; set; } = 7777;
}
