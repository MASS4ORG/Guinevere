namespace Guinevere.Timeline;

/// <summary>Default timeline styles, placed below application styles.</summary>
public static class TimelineStyles
{
    /// <summary>Gets the shared default sheet.</summary>
    public static StyleSheet Default { get; } = Load();
    /// <summary>Installs defaults once on a GUI instance.</summary>
    public static void Ensure(Gui gui)
    {
        if (!gui.StyleSheets.Contains(Default))
        {
            gui.StyleSheets.Insert(0, Default);
        }
    }
    static StyleSheet Load()
    {
        using var stream =
            typeof(TimelineStyles).Assembly.GetManifestResourceStream("Guinevere.Timeline.Styles.timeline.pss")!;
        using var reader = new StreamReader(stream);
        return StyleSheet.Parse(reader.ReadToEnd());
    }
}
