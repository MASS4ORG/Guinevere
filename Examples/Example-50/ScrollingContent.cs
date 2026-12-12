using Guinevere;

namespace Controls01;

public abstract partial class Program
{
    internal static int ScrollDemo;
    internal static string ScrollNodeId = "";
    static readonly string[] ScrollDemoNames = ["List", "Nested", "Programmatic", "Table"];

    internal static void ScrollingContent(Gui gui)
    {
        gui.SetTextColor(Token(gui, "text"));
        using (gui.Node().Expand().Direction(Axis.Horizontal).Gap(15).Enter())
        {
            using (gui.Node(220).Enter())
            {
                gui.DrawBackgroundRect(Token(gui, "surface"), radius: 8);

                using (gui.Node().Padding(10).Direction(Axis.Vertical).Gap(6).Enter())
                {
                    gui.DrawText("Scroll Demos", size: 16);

                    ScrollDemoMenu(gui);
                }
            }

            using (gui.Node().Expand().Padding(10).Enter())
            {
                gui.DrawBackgroundRect(Token(gui, "surface"), radius: 5);

                ScrollDemoContent(gui);
            }
        }
    }

    static void ScrollDemoContent(Gui gui)
    {
        switch (ScrollDemo)
        {
            case 0:
                BasicScroll(gui);
                break;
            case 1:
                NestedScroll(gui);
                break;
            case 3:
                TableDemo(gui);
                break;
            default:
                ProgrammaticScroll(gui);
                break;
        }
    }

    static void ScrollDemoMenu(Gui gui)
    {
        for (var i = 0; i < ScrollDemoNames.Length; i++)
        {
            var isSelected = i == ScrollDemo;
            var bgColor = isSelected ? Token(gui, "selected") : Color.Transparent;
            var textColor = isSelected ? Token(gui, "md-on-secondary-container") : Token(gui, "text-dim");

            using (gui.Node(190, 28).Margin(0, 0, 0, 4).Padding(8, 5).Enter())
            {
                gui.DrawBackgroundRect(bgColor, 3);
                gui.DrawText(ScrollDemoNames[i], color: textColor);

                if (gui.GetInteractable().OnClick())
                {
                    ScrollDemo = i;
                }
            }
        }

        if (ScrollDemo == 2)
        {
            ScrollPositionButtons(gui);
        }
    }

    static void ScrollPositionButtons(Gui gui)
    {
        gui.Node(0, 10);
        gui.DrawText("Jump to position:", size: 12, color: Token(gui, "text-dim"));
        if (ProgrammaticButton(gui, "Top", Token(gui, "surface")))
        {
            gui.ScrollToTop(ScrollNodeId);
        }

        if (ProgrammaticButton(gui, "Mid", Token(gui, "surface")))
        {
            gui.SetScrollPercentage(ScrollNodeId, Axis.Vertical, 0.5f);
        }

        if (ProgrammaticButton(gui, "Bottom", Token(gui, "surface")))
        {
            gui.ScrollToBottom(ScrollNodeId);
        }
    }

    static bool ProgrammaticButton(Gui gui, string label, Color backgroundColor)
    {
        var clicked = false;
        using (gui.Node(190, 26).Margin(0, 3, 0, 0).Enter())
        {
            if (gui.Pass == Pass.Pass2Render)
            {
                var interactable = gui.GetInteractable();
                gui.DrawBackgroundRect(interactable.OnHover()
                        ? Token(gui, "surface-hover")
                        : backgroundColor,
                    3);
                clicked = interactable.OnClick();
            }

            gui.DrawText(label, size: 12, color: Token(gui, "text"));
        }

        return clicked;
    }

    static void BasicScroll(Gui gui)
    {
        using (gui.Node().Expand().Padding(10).Enter())
        {
            gui.DrawText("Basic Vertical Scrolling", size: 18);
            gui.DrawText("Mouse wheel to scroll, Shift+wheel for horizontal", size: 13);

            using (gui.Node().Expand().Padding(10).Direction(Axis.Vertical).Gap(5).Margin(0, 15, 0, 0).Enter())
            {
                gui.DrawBackgroundRect(Token(gui, "md-surface-container-low"), 3);
                gui.ScrollContainer(scrollY: true);

                for (var i = 0; i < 40; i++)
                {
                    using (gui.Node(0, 40).Margin(0, 0, 0, 5).Padding(10).Enter())
                    {
                        var color = Token(gui, i % 2 == 0 ? "surface-hover" : "surface-active");
                        gui.DrawBackgroundRect(color, 2);
                        gui.DrawText($"Item {i + 1} - a scrollable row; click me", color: Token(gui, "text"));

                        if (gui.GetInteractable().OnClick())
                        {
                            gui.DrawText($"[CLICKED]", color: Token(gui, "warning"));
                        }
                    }
                }
            }
        }
    }

    static void NestedScroll(Gui gui)
    {
        using (gui.Node().Expand().Padding(10).Enter())
        {
            gui.DrawText("Independent Scrolling Areas", size: 18);
            gui.DrawText("Each panel scrolls separately; the right one scrolls in both axes", size: 13);

            using (gui.Node().Expand().Direction(Axis.Horizontal).Gap(10).Margin(0, 15, 0, 0).Enter())
            {
                using (gui.Node().Expand().Padding(10).Enter())
                {
                    gui.DrawBackgroundRect(Token(gui, "md-surface-container-low"), 3);
                    gui.DrawText("Left", size: 16);
                    gui.ScrollContainer(scrollY: true);

                    for (var i = 0; i < 25; i++)
                    {
                        using (gui.Node(0, 34).Margin(0, 0, 0, 3).Padding(8).Enter())
                        {
                            gui.DrawBackgroundRect(Token(gui, "surface"), 2);
                            gui.DrawText($"Left {i + 1}", color: Token(gui, "text"));
                        }
                    }
                }

                using (gui.Node().Expand().Padding(10).Enter())
                {
                    gui.DrawBackgroundRect(Token(gui, "md-surface-container-low"), 3);
                    gui.DrawText("Right (H+V)", size: 16);
                    gui.ScrollContainer(scrollX: true, scrollY: true);

                    for (var i = 0; i < 15; i++)
                    {
                        using (gui.Node(0, 40).Margin(0, 0, 0, 3).Direction(Axis.Horizontal).Gap(5).Enter())
                        {
                            for (var j = 0; j < 12; j++)
                            {
                                using (gui.Node(110, 34).Padding(5).Enter())
                                {
                                    var color = Token(gui, (i + j) % 2 == 0 ? "surface" : "surface-hover");
                                    gui.DrawBackgroundRect(color, 2);
                                    gui.DrawText($"R{i + 1}C{j + 1}", color: Token(gui, "text"), size: 12);
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    static void ProgrammaticScroll(Gui gui)
    {
        using (gui.Node().Expand().Padding(10).Enter())
        {
            gui.DrawText("Programmatic Scroll Control", size: 18);
            gui.DrawText("Use the jump buttons on the left; clicking an item scrolls to it", size: 13);

            using (gui.Node().Expand().Padding(10).Margin(0, 15, 0, 0).Enter())
            {
                gui.DrawBackgroundRect(Token(gui, "md-surface-container-low"), 3);

                gui.ScrollContainer(scrollY: true);
                ScrollNodeId = gui.CurrentNode.Id;

                for (var i = 0; i < 80; i++)
                {
                    using (gui.Node(0, 40).Margin(0, 0, 0, 4).Padding(10).Enter())
                    {
                        var progress = i / 79f;
                        gui.DrawBackgroundRect(Token(gui, i % 2 == 0 ? "surface" : "surface-hover"), 3);
                        gui.DrawText($"Item {(i + 1):00} — position {progress:P1}", color: Token(gui, "text"), size: 13);

                        if (gui.GetInteractable().OnClick())
                        {
                            var target = i / 79f;
                            gui.SetScrollPercentage(ScrollNodeId, Axis.Vertical, target);
                        }
                    }
                }
            }
        }
    }
}
