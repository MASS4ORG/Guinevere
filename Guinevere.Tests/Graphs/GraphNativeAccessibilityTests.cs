using Guinevere.Graphs;

namespace Guinevere.Tests.Graphs;

public sealed class GraphNativeAccessibilityTests
{
    static readonly GraphBounds Bounds = new(0, 0, 10, 10);
    static readonly Rect ScreenRect = new(0, 0, 10, 10);

    [Fact]
    public void PublishGraphMapsNodeMetadataToAnAccessibleElement()
    {
        var sink = new Sink();
        var view = new GraphElementView("n1", GraphElementRole.Node, Bounds, "Add", TypeName: "Number",
            StateDescription: "Running", Error: "Bad input");
        var semantics = new GraphElementSemantics("g/graph/n1", "g/graph/root", null, null, view, new Rect(1, 2, 3, 4),
            Focused: true, Selected: true, Virtualized: false, Position: 1, Count: 2,
            Actions: [GraphActionKind.Activate]);

        new GraphNativeAccessibility(sink, null).PublishGraph(semantics);

        var element = Assert.Single(sink.Elements);
        Assert.Equal("g/graph/n1", element.Id);
        Assert.Equal("g/graph/root", element.ParentId);
        Assert.Equal(GraphRoles.Node, element.Role);
        Assert.Equal("Add", element.Name);
        Assert.Equal("Node; Number; Running; Bad input", element.Description);
        Assert.Equal(new Rect(1, 2, 3, 4), element.Bounds);
        Assert.Equal(ControlVisualState.Focused | ControlVisualState.Selected, element.State);
        Assert.Equal(new[] { nameof(GraphActionKind.Activate) }, element.Actions);
        Assert.Equal("g", element.ScopeId);
        Assert.Equal("n1", element.Key);
        Assert.Null(element.Expanded);
    }

    [Fact]
    public void PublishGraphKeepsTheSurfaceKeylessAndScopedToItself()
    {
        var sink = new Sink();
        var surface = new GraphElementView("", GraphElementRole.Graph, Bounds, "Canvas", Enabled: false);

        new GraphNativeAccessibility(sink, null).PublishGraph(new GraphElementSemantics("g/graph", null, null, null,
            surface, ScreenRect, Focused: false, Selected: false, Virtualized: true, Position: 0, Count: 0));

        var element = Assert.Single(sink.Elements);
        Assert.Equal(GraphRoles.Graph, element.Role);
        Assert.Equal("g/graph", element.ScopeId);
        Assert.Null(element.Key);
        Assert.True(element.Virtualized);
        Assert.Equal(ControlVisualState.Disabled, element.State);
        Assert.Null(element.Actions);
        Assert.Equal("Graph", element.Description);
    }

    [Fact]
    public void PublishGraphReportsGroupExpansionAndEdgeEndpoints()
    {
        var sink = new Sink();
        var accessibility = new GraphNativeAccessibility(sink, null);
        var expanded = new GraphElementView("grp", GraphElementRole.Group, Bounds, "Frame",
            StateDescription: "Expanded 3 items");
        var collapsed = expanded with { StateDescription = "Collapsed" };
        var edge = new GraphElementView("e1", GraphElementRole.Edge, Bounds, "Link", SourceKey: "a", TargetKey: "b");

        accessibility.PublishGraph(new GraphElementSemantics("g/graph/grp", null, null, null, expanded, ScreenRect,
            false, false, false, 0, 1));
        accessibility.PublishGraph(new GraphElementSemantics("g/graph/grp", null, null, null, collapsed, ScreenRect,
            false, false, false, 0, 1));
        accessibility.PublishGraph(new GraphElementSemantics("g/graph/e1", null, "g/graph/a", "g/graph/b", edge,
            ScreenRect, false, false, false, 0, 1));

        Assert.True(sink.Elements[0].Expanded);
        Assert.False(sink.Elements[1].Expanded);
        Assert.Null(sink.Elements[2].Expanded);
        Assert.Equal("g/graph/a", sink.Elements[2].SourceId);
        Assert.Equal("g/graph/b", sink.Elements[2].TargetId);
        Assert.Equal(GraphRoles.Edge, sink.Elements[2].Role);
    }

    [Fact]
    public void AnnounceScopesFocusToTheElementAndKeepsOtherEventsGeneric()
    {
        var sink = new Sink();
        var accessibility = new GraphNativeAccessibility(sink, null);

        accessibility.Announce(new GraphSemanticEvent(GraphSemanticEventKind.FocusChanged, "n1", null, "Focused n1", "g"));
        accessibility.Announce(new GraphSemanticEvent(GraphSemanticEventKind.SelectionChanged, "n1", null, "Selected", "g"));
        accessibility.Announce(new GraphSemanticEvent(GraphSemanticEventKind.FocusChanged, null, null, "Focus cleared"));

        Assert.Equal<(string Scope, string Message, string? Element)>(("g", "Focused n1", "g/graph/n1"), sink.Announcements[0]);
        Assert.Equal<(string Scope, string Message, string? Element)>(("g", "Selected", null), sink.Announcements[1]);
        Assert.Equal<(string Scope, string Message, string? Element)>(("", "Focus cleared", null), sink.Announcements[2]);
    }

    [Fact]
    public void PublishForwardsControlSemanticsToControlSinks()
    {
        var sink = new Sink();
        var semantics = new ControlSemantics("c", ControlRole.None, "Canvas", "2 nodes", new Rect(0, 0, 1, 1),
            ControlVisualState.None);

        new GraphNativeAccessibility(sink, null).Publish(semantics);

        Assert.Equal(semantics, Assert.Single(sink.Controls));
    }

    [Fact]
    public void PublishIgnoresSemanticsWhenTheSinkHasNoControlChannel()
    {
        var sink = new TreeOnlySink();
        var semantics = new ControlSemantics("c", ControlRole.None, "Canvas", "", new Rect(0, 0, 1, 1),
            ControlVisualState.None);

        new GraphNativeAccessibility(sink, null).Publish(semantics);

        Assert.Empty(sink.Elements);
    }

    [Fact]
    public void TryDequeueMapsConnectToActivateAndKeepsTheKey()
    {
        var accessibility = new GraphNativeAccessibility(new Sink(),
            new ActionSource(new AccessibilityAction(nameof(GraphActionKind.Connect), "port-1")));

        Assert.True(accessibility.TryDequeue("g", out var action));
        Assert.Equal(new GraphAction(GraphActionKind.Activate, "port-1"), action);
    }

    [Fact]
    public void TryDequeuePassesOtherKindsThroughUnchanged()
    {
        var accessibility = new GraphNativeAccessibility(new Sink(),
            new ActionSource(new AccessibilityAction(nameof(GraphActionKind.Activate), "n1")));

        Assert.True(accessibility.TryDequeue("g", out var action));
        Assert.Equal(new GraphAction(GraphActionKind.Activate, "n1"), action);
    }

    [Fact]
    public void TryDequeueRejectsUnknownNamesAndMissingRequests()
    {
        var unknown = new GraphNativeAccessibility(new Sink(), new ActionSource(new AccessibilityAction("Explode")));
        var empty = new GraphNativeAccessibility(new Sink(), new ActionSource(null));
        var none = new GraphNativeAccessibility(new Sink(), null);

        Assert.False(unknown.TryDequeue("g", out _));
        Assert.False(empty.TryDequeue("g", out _));
        Assert.False(none.TryDequeue("g", out _));
    }

    [Fact]
    public void GraphRolesMapEachElementRoleToItsOwnControlRole()
    {
        Assert.Same(GraphRoles.Graph, GraphRoles.For(GraphElementRole.Graph));
        Assert.Same(GraphRoles.Node, GraphRoles.For(GraphElementRole.Node));
        Assert.Same(GraphRoles.Port, GraphRoles.For(GraphElementRole.Port));
        Assert.Same(GraphRoles.Edge, GraphRoles.For(GraphElementRole.Edge));
        Assert.Same(GraphRoles.Group, GraphRoles.For(GraphElementRole.Group));
    }

    [Fact]
    public void GraphRolesRejectUnknownElementRoles()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GraphRoles.For((GraphElementRole)99));
    }

    sealed class Sink : IAccessibilityTreeSink, IControlSemanticsSink
    {
        public List<AccessibilityElement> Elements { get; } = [];
        public List<ControlSemantics> Controls { get; } = [];
        public List<(string Scope, string Message, string? Element)> Announcements { get; } = [];

        public void PublishElement(AccessibilityElement element) => Elements.Add(element);

        public void Announce(string scopeId, string message, string? elementId = null) =>
            Announcements.Add((scopeId, message, elementId));

        public void Publish(ControlSemantics semantics) => Controls.Add(semantics);
    }

    sealed class TreeOnlySink : IAccessibilityTreeSink
    {
        public List<AccessibilityElement> Elements { get; } = [];

        public void PublishElement(AccessibilityElement element) => Elements.Add(element);

        public void Announce(string scopeId, string message, string? elementId = null)
        {
        }
    }

    sealed class ActionSource(AccessibilityAction? queued) : IAccessibilityActionSource
    {
        public bool TryDequeue(string scopeId, out AccessibilityAction action)
        {
            action = queued!;
            return queued is not null;
        }
    }
}
