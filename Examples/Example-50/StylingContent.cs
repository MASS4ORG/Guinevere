using Guinevere;

namespace Controls01;

public abstract partial class Program
{
    /// <summary>The <c>small</c> button class, sized by the sheet below rather than by a parameter.</summary>
    static readonly string[] SmallClass = ["small"];

    static readonly string Style = ReadGallerySheet("StylingContent.pss");

    /// <summary>The styling page's sheet, parsed once; its rules' source lines drive the highlight below.</summary>
    public static readonly StyleSheet StylingSheet = StyleSheet.Parse(Style, new StyleSheetOptions
    {
        SourceName = "StylingContent.pss",
        ResourceResolver = OpenBackground,
    });

    static Stream? OpenBackground(Uri uri)
    {
        if (uri.OriginalString != "panel.png")
        {
            return typeof(Program).Assembly.GetManifestResourceStream("Example_50.Backgrounds." + uri.OriginalString);
        }

        using var data = SliceTexture.Value.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        return new MemoryStream(data.ToArray());
    }

    // The element hovered in the last render pass, used by both passes of this frame so they agree.
    static StyleTarget? _hovered;
    static StyleTarget? _nextHovered;

    static void StylingContent(Gui gui)
    {
        if (gui.Pass == Pass.Pass1Build)
        {
            _hovered = _nextHovered;
            _nextHovered = null;
        }

        using (gui.StyledNode("VisualElement", id: "root").Expand().Enter())
        {
            gui.ScrollY();
            gui.DrawText("PSS-styled widgets", 24, Token(gui, "text"));

            using (gui.Node().Expand().Direction(Axis.Horizontal).Gap(10).Enter())
            {
                using (gui.StyledNode("VisualElement", ["card"]).Direction(Axis.Vertical).Enter())
                {
                    gui.ScrollY();
                    StyledTile(gui, "corners", "Per-corner radius");
                    StyledTile(gui, "gradient", "Gradient");
                    StyledTile(gui, "shadow", "Shadows");
                    StyledTile(gui, "faded", "Opacity 50%");
                    StyledTile(gui, "bold", "Bold italic");
                    StyledTile(gui, "phosphor", "PHOSPHOR");
                    _ = gui.Button("GLOW", classes: ["phosphor-button"]);
                    StyledTile(gui, "win95", "Win95 pattern");
                    StyledTile(gui, "luna", "Luna skin");
                    StyledTile(gui, "aqua", "Aqua stripes");
                    StyledTile(gui, "crt", "CRT scanlines");
                    StyledTile(gui, "sliced", "9-slice skin");
                }

                using (gui.StyledNode("VisualElement", ["card"]).Expand().Enter())
                {
                    SourceView(gui);
                }
            }
        }
    }

    /// <summary>The sheet source, scrollable, with the lines of the rules the hovered element uses highlighted.</summary>
    static void SourceView(Gui gui)
    {
        var used = UsedLines(gui);
        var caption = _hovered is { } target
            ? $"Rules used by {target.Type}{(target.Id is null ? "" : "#" + target.Id)}.{string.Join('.', target.Classes)}:hover"
            : "Hover a .btn or a tile to highlight the rules it uses.";
        gui.DrawText(caption, 13, Token(gui, "text-dim"));

        using (gui.Node().Expand().Padding(6).Enter())
        {
            gui.DrawBackgroundRect(Token(gui, "surface"), 6);
            gui.ScrollContainer(scrollY: true);
            var lines = Style.Split('\n');
            ScrollToFirst(gui, used, lines.Length);
            for (var i = 0; i < lines.Length; i++)
            {
                using (gui.Node().ExpandWidth().Height(16).Enter())
                {
                    var hit = used.Contains(i + 1);
                    if (hit)
                    {
                        gui.DrawBackgroundRect(Token(gui, "selected"), 2);
                    }

                    gui.DrawText($"{i + 1,3}  {lines[i]}", 12,
                        Token(gui, hit ? "text" : "text-dim"), centerInRect: false);
                }
            }
        }
    }

    static string? _scrolledFor;

    /// <summary>Scrolls the source view to the first highlighted line once per newly hovered element.</summary>
    static void ScrollToFirst(Gui gui, HashSet<int> used, int lineCount)
    {
        var key = _hovered is { } target ? $"{target.Type}#{target.Id}.{string.Join('.', target.Classes)}" : null;
        if (gui.Pass != Pass.Pass2Render || used.Count == 0 || key == _scrolledFor)
        {
            return;
        }

        _scrolledFor = key;
        gui.SetScrollPercentage(gui.CurrentNode.Id, Axis.Vertical, (used.Min() - 1f) / Math.Max(1, lineCount - 1));
    }

    /// <summary>The source lines of the page-sheet rules that match the hovered element.</summary>
    static HashSet<int> UsedLines(Gui gui)
    {
        if (_hovered is not { } target)
        {
            return [];
        }

        return
        [
            .. gui.StyleSheets.MatchedRules(target)
                .Where(static match => ReferenceEquals(match.Sheet, StylingSheet))
                .SelectMany(static match => match.Rule.Lines),
        ];
    }

    static void StyledTile(Gui gui, string id, string label)
    {
        var node = gui.StyledNode("VisualElement", ["tile"], id);
        using (node.Enter())
        {
            gui.DrawText(label);
        }

        NoteHover(gui, node, new StyleTarget("VisualElement", id, ["tile"], StyleState.Hover));
    }

    static void NoteHover(Gui gui, LayoutNode node, StyleTarget target)
    {
        if (gui.Pass == Pass.Pass2Render && gui.GetInteractable(node).OnHover())
        {
            _nextHovered = target;
        }
    }
}
