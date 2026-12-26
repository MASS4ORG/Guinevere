using Guinevere;
using Guinevere.Timeline;

namespace Example05;

/// <summary>Loads the example palettes and keeps one selected sheet on each GUI instance.</summary>
static class DemoThemes
{
    internal static IReadOnlyList<Content> Names { get; } = ["Graphite", "Paper", "High contrast"];
    static readonly StyleSheet[] Sheets = [Load("graphite"), Load("paper"), Load("contrast")];

    internal static void Apply(Gui gui, int selectedIndex)
    {
        TimelineStyles.Ensure(gui);
        ExcaliburStyles.Ensure(gui);
        var sheet = Sheets[selectedIndex];
        if (gui.StyleSheets.Contains(sheet))
        {
            return;
        }

        foreach (var candidate in Sheets)
        {
            gui.StyleSheets.Remove(candidate);
        }
        gui.StyleSheets.Add(sheet);
    }

    static StyleSheet Load(string name)
    {
        using var stream = typeof(DemoThemes).Assembly.GetManifestResourceStream($"Example05.Styles.{name}.pss")
            ?? throw new InvalidOperationException($"The timeline theme '{name}' is missing.");
        using var reader = new StreamReader(stream);
        return StyleSheet.Parse(reader.ReadToEnd());
    }
}
