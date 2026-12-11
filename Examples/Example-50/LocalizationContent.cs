using Guinevere;

namespace Controls01;

public abstract partial class Program
{
    static readonly string[] LocalizationFonts = ["Korean.otf", "Arabic.ttf", "Hebrew.ttf"];

    internal static void LocalizationRow(Gui gui)
    {
        foreach (var name in LocalizationFonts)
        {
            var family = $"Demo {name}";
            if (gui.Fonts.Resolve(family) is not null)
            {
                continue;
            }

            using var stream = typeof(Program).Assembly.GetManifestResourceStream($"Controls01.Fonts.LocalText-{name}")
                               ?? throw new InvalidOperationException($"The demo font {name} is missing.");
            gui.Fonts.RegisterStream(family, stream);
        }

        var font = gui.Fonts.Resolve("Demo Korean.otf, Demo Arabic.ttf, Demo Hebrew.ttf")!;
        var previousShaper = gui.TextShaper;
        gui.TextShaper = ComplexTextShaper.Instance;
        try
        {
            using (gui.Node().ExpandWidth().Direction(Axis.Vertical).Gap(5).Enter())
            {
                gui.SetTextFont(font);
                gui.SetTextColor(Token(gui, "text"));
                gui.DrawText("Demo fonts cover the sample characters.", size: 12);
                gui.DrawText("Japanese and Chinese wrapping", size: 14);
                gui.DrawText("今日は晴れです今日は晴れです你好世界你好世界", size: 18, wrapWidth: 130,
                    centerInRect: false, selectable: true);
                gui.DrawText("Edit and select words with Ctrl+Arrow or double-click", size: 12);
                gui.TextInput(ref _localizedJapanese).ExpandWidth();
                gui.DrawText("Korean syllables and jamo", size: 14);
                gui.TextInput(ref _localizedKorean).ExpandWidth();
                gui.DrawText("Mixed Arabic, Hebrew and Latin", size: 14);
                gui.TextInput(ref _localizedRtl).ExpandWidth();
            }
        }
        finally
        {
            gui.TextShaper = previousShaper;
        }
    }
}
