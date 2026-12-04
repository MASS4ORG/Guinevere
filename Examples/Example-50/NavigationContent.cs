using System.Numerics;
using Guinevere;

namespace Controls01;

public abstract partial class Program
{
    static int _nestedTab;
    static int _pillTab;
    static int _verticalTab;

    static readonly TreeViewState FileTreeState = new() { DefaultExpandedDepth = 1 };
    static readonly Action<Gui> FolderIconCallback = FolderIcon;
    static readonly Action<Gui> FileIconCallback = FileIcon;

    static readonly HashSet<string> PinnedRows = [];

    static readonly Dictionary<string, string> StatusBadges = new()
    {
        ["proj/src/core/engine"] = "M",
        ["proj/src/examples/tree"] = "M",
        ["proj/README.md"] = "U"
    };

    static readonly IReadOnlyList<TreeViewColumn> TreeColumns =
    [
        new TreeViewColumn("status", StatusCell) { Width = 28f, Classes = ["center"] },
        new TreeViewColumn("actions", PinCell) { Width = 24f, Classes = ["center"], Interactive = true }
    ];

    internal static string _treeStatus = "Click a row — double-click a folder or use the arrow keys to open it";

    internal static string _treeCrumbStatus = "Select a row; the trail then shows its path. Click a crumb to jump there.";

    static readonly string[] NestedTabTitles = ["Overview", "Details", "History"];

    static string _menuStatus = "Choose a menu — hover a title to switch, submenus cascade on hover";

    static bool _showStatusBar = true;
    static bool _showToolbar = true;

    const string HorizontalTabsId = "navigation-horizontal-tabs";

    const string FolderGlyph = "📁";
    const string FileGlyph = "📄";

    internal static void NavigationContent(Gui gui)
    {
        using (gui.Node().Expand().Direction(Axis.Vertical).Gap(16).Padding(10).Enter())
        {
            gui.SetTextColor(Color.Green);
            gui.ScrollY();

            Section(gui, "Horizontal Tabs", () => HorizontalTabsContent(gui));

            Section(gui, "Pill Tabs", () =>
            {
                // A subtree token recolors the active pill without a color parameter.
                gui.SetStyleToken("selected", Color.FromArgb(255, 76, 175, 80));
                gui.PillTabs(ref _pillTab, tabs =>
                {
                    tabs.Tab("Overview", () => gui.DrawText("Overview content", size: 12,
                        color: Token(gui, "text-dim")));
                    tabs.Tab("Details", () => gui.DrawText("Details content", size: 12,
                        color: Token(gui, "text-dim")));
                    tabs.Tab("History", () => gui.DrawText("History content", size: 12,
                        color: Token(gui, "text-dim")));
                });
            });

            Section(gui, "Vertical Tabs", () =>
            {
                using (gui.Node().Height(140).Direction(Axis.Horizontal).Enter())
                {
                    gui.VerticalTabs(ref _verticalTab, tabs =>
                    {
                        tabs.Tab("Overview", () => gui.DrawText("Overview content", size: 12,
                            color: Token(gui, "text-dim")));
                        tabs.Tab("Details", () => gui.DrawText("Details content", size: 12,
                            color: Token(gui, "text-dim")));
                        tabs.Tab("History", () => gui.DrawText("History content", size: 12,
                            color: Token(gui, "text-dim")));
                    });
                }
            });

            Section(gui, "Menu Bar", () => MenuBarContent(gui));

            Section(gui, "Tree View & Breadcrumb", () => TreeViewBreadcrumb(gui));
        }
    }

    internal static void MenuBarContent(Gui gui)
    {
        gui.MenuBar(static menu =>
        {
            menu.Menu("File", static file =>
            {
                file.Item("New", static () => _menuStatus = "File > New", "Ctrl+N");
                file.Item("Open…", static () => _menuStatus = "File > Open", "Ctrl+O");
                file.Separator();
                file.Item("Save", static () => _menuStatus = "File > Save", "Ctrl+S");
                file.Item("Save As…", static () => _menuStatus = "File > Save As", "Ctrl+Shift+S");
                file.Separator();
                file.Item("Exit", static () => _menuStatus = "File > Exit");
            });

            menu.Menu("Edit", static edit =>
            {
                edit.Item("Undo", static () => _menuStatus = "Edit > Undo", "Ctrl+Z");
                edit.Item("Redo", static () => _menuStatus = "Edit > Redo", "Ctrl+Y");
                edit.Separator();
                edit.Item("Cut", static () => _menuStatus = "Edit > Cut", "Ctrl+X");
                edit.Item("Copy", static () => _menuStatus = "Edit > Copy", "Ctrl+C");
                edit.Item("Paste", static () => _menuStatus = "Edit > Paste", "Ctrl+V");
            });

            menu.Menu("View", static view =>
            {
                view.CheckItem("Toolbar", static () => _showToolbar, static value => _showToolbar = value);
                view.CheckItem("Status Bar", static () => _showStatusBar, static value => _showStatusBar = value);
                view.Separator();
                view.Submenu("Zoom", static zoom =>
                {
                    zoom.Item("Zoom In", static () => _menuStatus = "View > Zoom In", "Ctrl+=");
                    zoom.Item("Zoom Out", static () => _menuStatus = "View > Zoom Out", "Ctrl+-");
                    zoom.Item("Reset Zoom", static () => _menuStatus = "View > Reset Zoom", "Ctrl+0");
                });
                view.Separator();
                view.Item("Full Screen", static () => _menuStatus = "View > Full Screen", "F11", enabled: false);
            });

            menu.Menu("Help", static help =>
            {
                help.Item("Documentation", static () => _menuStatus = "Help > Documentation", "F1");
                help.Item("Check for Updates…", static () => _menuStatus = "Help > Updates");
                help.Separator();
                help.Item("About", static () => _menuStatus = "Help > About");
            });
        });

        gui.DrawText(_menuStatus, size: 12, color: Token(gui, "text-dim"), wrapWidth: 560);
    }

    internal static void TreeViewBreadcrumb(Gui gui)
    {
        using (gui.Node().Height(250).Enter())
        {
            gui.SetTextColor(Color.Blue);
            gui.Breadcrumb(FileTrail()).Height(32);

            using (gui.Node().Margin(0, 10, 0, 0).Height(190).Direction(Axis.Horizontal).Gap(12).Enter())
            {
                using (gui.Node(270).Enter())
                {
                    gui.TreeView(FileTreeState, FileTree(), onClick: OnTreeClick, columns: TreeColumns);
                }

                using (gui.Node().Expand().Padding(8).Direction(Axis.Vertical).Gap(10).Enter())
                {
                    gui.DrawText("Project Explorer", size: 14, color: Token(gui, "text"));
                    gui.DrawText(_treeStatus, size: 12, color: Token(gui, "text-dim"),
                        wrapWidth: 420);
                    gui.DrawText(_treeCrumbStatus, size: 12, color: Token(gui, "text-dim"),
                        wrapWidth: 420);

                    using (gui.Node().Margin(0, 10, 0, 0).Direction(Axis.Vertical).Gap(4).Enter())
                    {
                        gui.DrawText("Arrow keys navigate, Enter activates", size: 11,
                            color: Token(gui, "text-dim"));
                        gui.DrawText("Click a folder's arrow, double-click the row", size: 11,
                            color: Token(gui, "text-dim"));
                        gui.DrawText("The breadcrumb above follows the selection", size: 11,
                            color: Token(gui, "text-dim"));
                        gui.DrawText("Right / middle click are reported too", size: 11,
                            color: Token(gui, "text-dim"));
                    }
                }
            }
        }
    }

    internal static IReadOnlyList<TreeItem> FileTree()
    {
        return
        [
            new TreeItem("proj", "Guinevere", 0, true, FolderIconCallback),
            new TreeItem("proj/src", "src", 1, true, FolderIconCallback),
            new TreeItem("proj/src/core", "Core", 2, true, FolderIconCallback),
            new TreeItem("proj/src/core/engine", "Engine.cs", 3, false, FileIconCallback),
            new TreeItem("proj/src/core/renderer", "Renderer.cs", 3, false, FileIconCallback),
            new TreeItem("proj/src/examples", "Examples", 2, true, FolderIconCallback),
            new TreeItem("proj/src/examples/progress", "ProgressDemo.cs", 3, false, FileIconCallback),
            new TreeItem("proj/src/examples/tree", "TreeDemo.cs", 3, false, FileIconCallback),
            new TreeItem("proj/tests", "Tests", 1, true, FolderIconCallback),
            new TreeItem("proj/tests/unit", "LayoutTests.cs", 2, false, FileIconCallback),
            new TreeItem("proj/tests/unit/tree", "TreeViewTests.cs", 2, false, FileIconCallback),
            new TreeItem("proj/README.md", "README.md", 1, false, FileIconCallback),
            new TreeItem("assets", "Assets", 0, true, FolderIconCallback),
            new TreeItem("assets/textures", "Textures", 1, true, FolderIconCallback),
            new TreeItem("assets/textures/player", "player.png", 2, false, FileIconCallback),
            new TreeItem("assets/textures/tile", "tile.png", 2, false, FileIconCallback),
            new TreeItem("assets/audio", "Audio", 1, true, FolderIconCallback),
            new TreeItem("assets/audio/bgm", "bgm.ogg", 2, false, FileIconCallback)
        ];
    }

    static void HorizontalTabsContent(Gui gui)
    {
        gui.Tabs(ref _nestedTab, tabs =>
        {
            foreach (var title in NestedTabTitles)
            {
                tabs.Tab(title, () => gui.DrawText($"{title} content", size: 12,
                    color: Token(gui, "text-dim")), closable: true);
            }
        }, id: HorizontalTabsId);

        using (gui.Node().Margin(0, 6, 0, 0).Direction(Axis.Horizontal).Gap(8).Enter())
        {
            gui.DrawText("Middle-click a tab to close it", size: 11,
                color: Token(gui, "text-dim"));

            if (gui.Button("Restore", classes: SmallClass).Width(72).Height(24).Clicked)
            {
                gui.RestoreTabs(HorizontalTabsId);
                _nestedTab = 0;
            }
        }
    }

    static IReadOnlyList<BreadcrumbItem> FileTrail()
    {
        var selectedId = FileTreeState.SelectedId;
        if (string.IsNullOrEmpty(selectedId))
        {
            return
            [
                new BreadcrumbItem(Content.Row(FolderGlyph, "Guinevere"), () => NavigateTo("proj"),
                    Children: ChildrenOf("proj")),
                new BreadcrumbItem("Nothing selected", IsCurrent: true)
            ];
        }

        var segments = selectedId.Split('/');
        var crumbs = new List<BreadcrumbItem>();
        for (var i = 0; i < segments.Length; i++)
        {
            var path = string.Join('/', segments.Take(i + 1));
            var label = i == 0 ? "Guinevere" : segments[i];
            var isLeaf = i == segments.Length - 1;

            crumbs.Add(new BreadcrumbItem(Content.Row(IsFolder(path) ? FolderGlyph : FileGlyph, label),
                isLeaf ? null : () => NavigateTo(path),
                IsCurrent: isLeaf,
                Children: ChildrenOf(path)));
        }
        return crumbs;
    }

    /// <summary>Direct children of <paramref name="path"/>, as crumbs that jump to the child's folder.</summary>
    static IReadOnlyList<BreadcrumbItem> ChildrenOf(string path)
    {
        var childDepth = path.Split('/').Length;
        var prefix = $"{path}/";

        return FileTree()
            .Where(row => row.Depth == childDepth && row.Id.StartsWith(prefix))
            .Select(row => new BreadcrumbItem(Content.Row(row.HasChildren ? FolderGlyph : FileGlyph, row.Label),
                () => NavigateTo(row.Id)))
            .ToList();
    }

    static bool IsFolder(string path)
    {
        var depth = path.Split('/').Length - 1;
        return FileTree().Any(row => row.Depth == depth && row.Id == path && row.HasChildren);
    }

    static void NavigateTo(string path)
    {
        var segments = path.Split('/');
        var prefix = "";
        foreach (var segment in segments)
        {
            prefix = prefix.Length == 0 ? segment : $"{prefix}/{segment}";
            FileTreeState.SetExpanded(prefix, true);
        }

        FileTreeState.SelectedId = path;
        _treeCrumbStatus = $"Jumped to {segments[^1]} — the tree follows the trail.";
    }

    internal static void OnTreeClick(TreeViewEvent evt)
    {
        _treeStatus = evt.Button switch
        {
            MouseButton.Right => $"Right-clicked {evt.Item.Label}",
            MouseButton.Middle => $"Middle-clicked {evt.Item.Label}",
            _ => evt.ClickCount >= 2 ? $"Double-clicked {evt.Item.Label}" : $"Selected {evt.Item.Label}"
        };

        if (evt.Button == MouseButton.Left && !string.IsNullOrEmpty(evt.Item.Id))
        {
            _treeCrumbStatus = $"The trail now shows the path to {evt.Item.Label}.";
        }
    }

    static void StatusCell(Gui gui, TreeItem item)
    {
        if (StatusBadges.TryGetValue(item.Id, out var badge))
        {
            gui.DrawText(badge, 11, Token(gui, "text-dim"));
        }
    }

    static void PinCell(Gui gui, TreeItem item)
    {
        var interactable = gui.GetInteractable();
        var pinned = PinnedRows.Contains(item.Id);
        gui.DrawText(WidgetIcons.Check, 10, pinned ? Token(gui, "text") : Token(gui, "text-disabled"));

        if (gui.Pass == Pass.Pass2Render && interactable.OnClick() && !PinnedRows.Remove(item.Id))
        {
            PinnedRows.Add(item.Id);
        }
    }

    static void FolderIcon(Gui gui)
    {
        if (gui.Pass != Pass.Pass2Render)
        {
            return;
        }

        var rect = gui.CurrentNode.Rect;
        var center = new Vector2(rect.X + rect.W / 2f, rect.Y + rect.H / 2f);
        gui.DrawCircleFilled(center, MathF.Min(rect.W, rect.H) * 0.32f, Color.FromArgb(255, 235, 179, 63));
    }

    static void FileIcon(Gui gui)
    {
        if (gui.Pass != Pass.Pass2Render)
        {
            return;
        }

        var rect = gui.CurrentNode.Rect;
        var center = new Vector2(rect.X + rect.W / 2f, rect.Y + rect.H / 2f);
        gui.DrawCircleFilled(center, MathF.Min(rect.W, rect.H) * 0.26f, Color.FromArgb(255, 150, 170, 190));
    }
}
