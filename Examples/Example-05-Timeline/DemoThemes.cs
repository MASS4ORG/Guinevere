using Guinevere;
using Guinevere.Timeline;

namespace Example05;

/// <summary>Loads the example palettes and keeps one selected sheet on each GUI instance.</summary>
static class DemoThemes
{
    internal static IReadOnlyList<Content> Names { get; } = ["Graphite", "Paper", "High contrast", "Studio"];
    static readonly StyleSheet[] Sheets =
        [Load("graphite"), Load("paper"), Load("contrast"), Load("studio")];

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

    // A theme is a set of color variables; the shared rules style every part with them.
    static StyleSheet Load(string name) => StyleSheet.Parse(Read(name) + "\n" + Read("parts"));

    static string Read(string name)
    {
        using var stream = typeof(DemoThemes).Assembly.GetManifestResourceStream($"Example05.Styles.{name}.pss")
            ?? throw new InvalidOperationException($"The timeline style sheet '{name}' is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
