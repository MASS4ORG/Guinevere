using System.Runtime.CompilerServices;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;

namespace Guinevere.Tests;

/// <summary>Exercises scoped data lifetime, stable references and updates across complete two-pass frames.</summary>
public class GuiDataTests
{
    /// <summary>Named scopes isolate data and controls while legacy keys remain global.</summary>
    [Fact]
    public void NamedScopesIsolateValuesAndControls()
    {
        using var harness = new FrameHarness();
        harness.Frame(gui =>
        {
            gui.SetValue(9, "shared");
            foreach (var name in new[] { "popup", "tooltip" })
            {
                using var scope = gui.EnterDataScope(name);
                gui.SetData(name, "value");
                Assert.Equal(name, gui.GetData("", "value"));
                Assert.Equal(9, gui.GetValue(0, "shared"));
                var state = gui.ControlState("same", () => new State(name));
                Assert.Equal(name, state.Name);
                Assert.Same(state, gui.TryGetControlState<State>("same"));
                using var item = gui.ItemKey(7);
                gui.Node(10, 10, "same");
            }
            Assert.Null(gui.TryGetControlState<State>("same"));
            Assert.Equal("root", gui.GetData("root", "value"));
            using (gui.EnterDataScope("popup"))
            {
                Assert.Equal("popup", gui.GetData("", "value"));
            }
        });
        Assert.NotEqual(harness.Gui.RootNode!.ChildNodes[0].Id, harness.Gui.RootNode.ChildNodes[1].Id);
    }

    /// <summary>Nodes with ids never seen again are forgotten, so a long stream of rows keeps memory flat.</summary>
    [Fact]
    public void StreamedNodeIdentitiesAreForgotten()
    {
        using var harness = new FrameHarness();
        harness.Gui.IdentityRetainPasses = 8;
        for (var frame = 0; frame < 600; frame++)
        {
            var current = frame;
            harness.Frame(gui =>
            {
                for (var row = 0; row < 5; row++)
                {
                    using (gui.Node(10, 10, $"row{current}/{row}").Enter())
                    {
                        gui.Node(5, 5);
                    }
                }
            });
        }

        Assert.InRange(harness.Gui.IdentityCount, 1, 400);
    }

    /// <summary>Automatic data inside a node survives the node being absent far longer than identities are kept.</summary>
    [Fact]
    public void DataOutlivesTheEvictionOfItsNode()
    {
        using var harness = new FrameHarness();
        harness.Gui.IdentityRetainPasses = 8;
        static int Panel(Gui gui, int? write)
        {
            using (gui.Node(10, 10, "panel").Enter())
            {
                using (gui.Node(5, 5).Enter())
                {
                    ref var value = ref gui.GetData(0);
                    if (write is { } number)
                    {
                        value = number;
                    }

                    return value;
                }
            }
        }

        harness.Frame(gui => Panel(gui, 42));
        for (var frame = 0; frame < 300; frame++)
        {
            harness.Frame(static gui => gui.Node(1, 1));
        }

        var read = -1;
        harness.Frame(gui => read = Panel(gui, null));

        Assert.Equal(42, read);
    }

    /// <summary>Setting a node context restores its parent and survives re-entry without leaking style values.</summary>
    [Fact]
    public void NodeScopesInheritAndRestoreData()
    {
        using var harness = new FrameHarness();
        harness.Frame(static gui =>
        {
            gui.SetData(1, "count");
            var rootColor = gui.Pass == Pass.Pass1Build ? Color.Green : Color.Red;
            gui.SetTextColor(rootColor);
            var panel = gui.Node(100, 100, "panel");
            using (panel.Enter())
            {
                gui.SetDataScope("panel");
                gui.SetData(2, "count");
                gui.SetTextColor(Color.Blue);
                using (gui.Node(10, 10).Enter())
                {
                    Assert.Equal(2, gui.GetData(0, "count"));
                    Assert.Equal(Color.Blue, gui.CurrentNodeScope.Get<LayoutNodeScopeTextColor>().Value);
                }
                gui.SetDataScope("panel");
                Assert.Equal(2, gui.GetData(0, "count"));
                using (gui.EnterDataScope("nested"))
                {
                    gui.SetData(3, "count");
                    Assert.Equal(3, gui.GetData(0, "count"));
                }
                Assert.Equal(2, gui.GetData(0, "count"));
            }
            Assert.Equal(1, gui.GetData(0, "count"));
            Assert.Equal(rootColor, gui.CurrentNodeScope.Get<LayoutNodeScopeTextColor>().Value);
            using (panel.Enter())
            {
                Assert.Equal(2, gui.GetData(0, "count"));
            }

            Assert.Equal(1, gui.GetData(0, "count"));
        });
    }

    /// <summary>Anonymous scopes and data follow call occurrences and keyed items through reorder and absence.</summary>
    [Fact]
    public void AutomaticDataPersistsForReappearingItems()
    {
        using var harness = new FrameHarness();
        var order = new StrongBox<int[]>([1, 2]);
        var values = new Dictionary<int, int>();
        var increment = new StrongBox<bool>(true);
        void Draw(Gui gui)
        {
            foreach (var item in order.Value!)
            {
                using var key = gui.ItemKey(item);
                using var scope = gui.EnterDataScope();
                ref var value = ref gui.GetData(item);
                if (increment.Value && gui.Pass == Pass.Pass1Build)
                {
                    value += 10;
                }

                values[item] = value;
                gui.Node(10, 10);
            }
        }
        harness.Frame(Draw);
        increment.Value = false;
        order.Value = [2];
        harness.Frame(Draw);
        order.Value = [2, 1, 3];
        harness.Frame(Draw);
        Assert.Equal(11, values[1]);
        Assert.Equal(12, values[2]);
        Assert.Equal(3, values[3]);
    }

    /// <summary>Data keys use typed equality and tolerate collisions without sharing unrelated contexts.</summary>
    [Fact]
    public void TypedScopeKeysAndAnonymousOccurrencesAreIndependent()
    {
        using var harness = new FrameHarness();
        harness.Frame(gui =>
        {
            using (gui.EnterDataScope(1))
            {
                gui.SetData("integer", "value");
            }

            using (gui.EnterDataScope("1"))
            {
                gui.SetData("string", "value");
            }

            using (gui.EnterDataScope(new Collision(1)))
            {
                gui.SetData("first", "value");
            }

            using (gui.EnterDataScope(new Collision(2)))
            {
                gui.SetData("second", "value");
            }

            using (gui.EnterDataScope(1))
            {
                Assert.Equal("integer", gui.GetData("", "value"));
            }

            using (gui.EnterDataScope("1"))
            {
                Assert.Equal("string", gui.GetData("", "value"));
            }

            using (gui.EnterDataScope(new Collision(1)))
            {
                Assert.Equal("first", gui.GetData("", "value"));
            }

            using (gui.EnterDataScope(new Collision(2)))
            {
                Assert.Equal("second", gui.GetData("", "value"));
            }

            for (var i = 0; i < 3; i++)
            {
                Assert.Equal(i, gui.GetData(i));
            }

            Assert.Throws<ArgumentNullException>(() => gui.EnterDataScope<string>(null!));
        });
    }

    /// <summary>References survive dictionary growth, and clearing detaches them without disposing their values.</summary>
    [Fact]
    public void ReferencesRemainStableUntilExplicitClear()
    {
        using var harness = new FrameHarness();
        harness.Frame(static gui =>
        {
            ref var value = ref gui.GetData(1, "original");
            for (var i = 0; i < 1000; i++)
            {
                gui.SetData(i, i.ToString());
            }

            value = 42;
            Assert.Equal(42, gui.GetData(0, "original"));
            var resource = new Resource();
            gui.SetData(resource, "resource");
            gui.ClearData();
            Assert.False(resource.Disposed);
            value = 99;
            Assert.Equal(5, gui.GetData(5, "original"));
            Assert.Equal(99, value);
        });
    }

    /// <summary>Named updates run once per frame and preserve their snapshot even if a ref changes during rendering.</summary>
    [Fact]
    public void UpdatesReturnTheSameValueAcrossPasses()
    {
        using var harness = new FrameHarness();
        var updates = 0;
        var expected = new StrongBox<int>(1);
        void Draw(Gui gui)
        {
            var value = gui.UpdateData(0, old => { updates++; return old + 1; }, "counter");
            Assert.Equal(expected.Value, value);
            gui.SetData(50, "counter");
            Assert.Equal(expected.Value, gui.UpdateData(0, _ => throw new Exception(), "counter"));
            Assert.Throws<ArgumentNullException>(() => gui.UpdateData(0, null!));
        }
        harness.Frame(Draw);
        expected.Value = 51;
        harness.Frame(Draw);
        Assert.Equal(2, updates);
    }

    /// <summary>Scope disposal order and unclosed pass boundaries are diagnosed without corrupting the context.</summary>
    [Fact]
    public void ScopeLifetimeIsValidated()
    {
        using var harness = new FrameHarness();
        harness.Frame(gui =>
        {
            var outer = gui.EnterDataScope("outer");
            var inner = gui.EnterDataScope("inner");
            Assert.Throws<InvalidOperationException>(() => outer.Dispose());
            Assert.Throws<InvalidOperationException>(() => gui.SetStage(Pass.Pass2Render));
            inner.Dispose();
            using (gui.Node(10, 10).Enter())
            {
                Assert.Throws<InvalidOperationException>(() => outer.Dispose());
            }

            outer.Dispose();
            Assert.Throws<InvalidOperationException>(() => outer.Dispose());
            default(DataScope).Dispose();
        });
    }

    /// <summary>Warm named data access and typed scope entry do not allocate.</summary>
    [Fact]
    public void WarmDataAccessDoesNotAllocate()
    {
        using var harness = new FrameHarness();
        harness.Frame(static gui =>
        {
            for (var i = 0; i < 100; i++)
            {
                using var scope = gui.EnterDataScope(123);
                gui.SetData(1, "value");
            }
            var allocated = AllocationProbe.Steady(() =>
            {
                for (var i = 0; i < 100; i++)
                {
                    using var scope = gui.EnterDataScope(123);
                    gui.SetData(gui.GetData(0, "value") + 1, "value");
                }
            });
            Assert.Equal(0, allocated);
        });
    }

    /// <summary>Automatically selected node contexts stay independent across both passes and frames.</summary>
    [Fact]
    public void AutomaticNodeDataScopesResetEachPass()
    {
        using var harness = new FrameHarness();
        static void Draw(Gui gui)
        {
            for (var i = 0; i < 2; i++)
            {
                using var node = gui.Node(20, 20).Enter();
                gui.SetDataScope();
                Assert.Equal(i, gui.GetData(i, "value"));
                gui.SetDataScope(i);
                Assert.Equal(i + 10, gui.GetData(i + 10, "value"));
            }
        }
        harness.Frame(Draw);
        harness.Frame(Draw);
    }

    /// <summary>Popup content and tooltip hover timers remain independent when their explicit names are scoped.</summary>
    [Fact]
    public void PopupsAndTooltipsDoNotLeakScopedState()
    {
        using var harness = new FrameHarness(600, 400);
        var open = new[] { true, false };
        var builds = new[] { 0, 0 };
        var show = false;
        var delay = new StrongBox<float>(1f);
        void Draw(Gui gui)
        {
            for (var i = 0; i < 2; i++)
            {
                using var scope = gui.EnterDataScope(i);
                var index = i;
                gui.Popup(ref open[i], () =>
                {
                    ref var data = ref gui.GetData(index, "content");
                    Assert.Equal(index, data);
                    if (gui.Pass == Pass.Pass1Build)
                    {
                        builds[index]++;
                    }
                }, position: new Vector2(i * 250, 150), closeOnClickOutside: false, id: "popup");
                var anchor = gui.Node(50, 30, "anchor").AbsoluteScreen(i * 100, 0);
                gui.Tooltip(anchor, "tip", delay.Value, id: "tip");
                if (i == 1 && gui.Pass == Pass.Pass2Render)
                {
                    show = gui.RootNode!.ChildNodes[^1].StyleTarget!.Value.Modifiers?.Contains("closed") != true;
                }
            }
        }
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(10, 10));
        harness.Frame(Draw);
        harness.Gui.Time.Update(2);
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(110, 10));
        harness.Frame(Draw);
        Assert.False(show);
        delay.Value = 0;
        open[1] = true;
        harness.Frame(Draw);
        Assert.True(show);
        Assert.True(builds[0] > builds[1]);
        Assert.Equal(1, builds[1]);
    }

    sealed record State(string Name);
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    readonly record struct Collision(int Value)
    {
        public override int GetHashCode() => 0;
    }
    sealed class Resource : IDisposable
    {
        internal bool Disposed;
        public void Dispose() => Disposed = true;
    }
}
