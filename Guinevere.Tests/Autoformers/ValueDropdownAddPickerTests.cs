using Autoformers;
using Guinevere.Tests.Controls;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Verifies ValueDropdown with DrawDropdownForListElements = false: elements draw plainly and the add control picks.</summary>
public sealed class ValueDropdownAddPickerTests
{
    sealed class Model
    {
        [ValueDropdown(nameof(Options), DrawDropdownForListElements = false)]
        public List<int> Plain { get; set; } = [1, 2];

        [ValueDropdown(nameof(Options), DrawDropdownForListElements = false, IsUniqueList = true)]
        public List<int> Unique { get; set; } = [1, 2];

        [ValueDropdown(nameof(Options), DrawDropdownForListElements = false, ExcludeExistingValuesInList = true)]
        public List<int> Exclusive { get; set; } = [1, 2];

        public static IEnumerable<ValueOption<int>> Options() => [new("One", 1), new("Two", 2), new("Three", 3)];
    }

    static FormField Field(Model target, string name, List<FormFailure>? failures = null) =>
        FormField.ForMember(typeof(Model).GetProperty(name)!, target,
            new FormOptions { FailureReporter = failure => failures?.Add(failure) });

    static CollectionField Collection(FormField field) => CollectionField.TryCreate(field)!;

    [Fact]
    public void ElementsDrawPlainlyWhileTheListAddsByPick()
    {
        var collection = Collection(Field(new Model(), nameof(Model.Plain)));
        var entries = collection.Entries();

        Assert.True(collection.AddsByDropdown);
        Assert.Equal(2, entries.Count);
        Assert.All(entries, static entry => Assert.False(entry.HasValueDropdown));
    }

    [Fact]
    public void PlainAddPickOffersEveryOptionAndAppendsADuplicate()
    {
        var model = new Model();
        var collection = Collection(Field(model, nameof(Model.Plain)));

        Assert.Equal([1, 2, 3], collection.AddOptions().Select(static option => option.Value));
        Assert.True(collection.AddValue(2));
        Assert.Equal([1, 2, 2], model.Plain);
    }

    [Fact]
    public void UniqueAddPickOffersOnlyOptionsNoElementHolds()
    {
        var collection = Collection(Field(new Model(), nameof(Model.Unique)));

        Assert.Equal([3], collection.AddOptions().Select(static option => option.Value));
    }

    [Fact]
    public void UniqueAddPickRefusesAHeldValueWithoutMutatingAndReportsIt()
    {
        var model = new Model();
        var failures = new List<FormFailure>();
        var collection = Collection(Field(model, nameof(Model.Unique), failures));

        Assert.False(collection.AddValue(1));
        Assert.Equal([1, 2], model.Unique);
        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);

        Assert.True(collection.AddValue(3));
        Assert.Equal([1, 2, 3], model.Unique);
    }

    [Fact]
    public void ExcludeExistingAddPickHidesAndRefusesHeldValues()
    {
        var model = new Model();
        var failures = new List<FormFailure>();
        var collection = Collection(Field(model, nameof(Model.Exclusive), failures));

        Assert.Equal([3], collection.AddOptions().Select(static option => option.Value));
        Assert.False(collection.AddValue(2));
        Assert.Equal([1, 2], model.Exclusive);
        Assert.Single(failures);
    }

    [Fact]
    public void FullUniqueListOffersNothingAndRefusesEveryValue()
    {
        var model = new Model { Unique = [1, 2, 3] };
        var collection = Collection(Field(model, nameof(Model.Unique)));

        Assert.Empty(collection.AddOptions());
        Assert.False(collection.AddValue(3));
        Assert.Equal([1, 2, 3], model.Unique);
    }

    [Fact]
    public void SharedAddPickOffersOnlyOptionsEveryOwnerOffersAndAppendsToEach()
    {
        var first = new Observed { Picks = [1, 2] };
        var second = new Observed { Picks = [4] };
        var collection = SharedCollection([], first, second);

        Assert.Equal([3], collection.AddOptions().Select(static option => option.Value));
        Assert.True(collection.AddValue(3));

        Assert.Equal([1, 2, 3], first.Picks);
        Assert.Equal([4, 3], second.Picks);
        Assert.Equal(3, Assert.Single(first.Changes).NewValue);
        Assert.Equal(3, Assert.Single(second.Changes).NewValue);
    }

    [Fact]
    public void SharedAddPickWritesNoOwnerWhenAnyOwnerAlreadyHoldsTheValue()
    {
        var first = new Observed { Picks = [1, 2] };
        var second = new Observed { Picks = [3, 4] };
        var failures = new List<FormFailure>();
        var collection = SharedCollection(failures, first, second);

        Assert.False(collection.AddValue(3));

        Assert.Equal([1, 2], first.Picks);
        Assert.Equal([3, 4], second.Picks);
        Assert.Empty(first.Changes);
        Assert.Empty(second.Changes);
        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);
    }

    [Fact]
    public void AddPickListDrawsNoElementDropdownButOffersAnAddPicker()
    {
        using var harness = new FrameHarness(600, 500);
        var field = Field(new Model(), nameof(Model.Plain));
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.FormField(field, "picks", context);

        harness.Frame(Draw);

        var nodes = MultiDropdownTests.Nodes(harness.Gui.RootNode!).ToArray();
        Assert.DoesNotContain(nodes, static node => node.Id.EndsWith("/value/button", StringComparison.Ordinal));
        Assert.Contains(nodes, static node => node.Id.EndsWith("/add/button", StringComparison.Ordinal));
    }

    [Fact]
    public void ClickingAChoiceAppendsItOnceNotifiesOnceAndDropsItFromTheUniqueOffer()
    {
        using var harness = new FrameHarness(600, 500);
        var model = new Live();
        var field = FormField.ForMember(typeof(Live).GetProperty(nameof(Live.Picks))!, model, new FormOptions());
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.FormField(field, "picks", context);

        harness.Frame(Draw);
        PickChoice(harness, Draw, "/add/list/1");

        Assert.Equal([1, 3], model.Picks);
        var change = Assert.Single(model.Changes);
        Assert.Equal(CollectionChangeKind.Add, change.Kind);
        Assert.Equal(3, change.NewValue);

        harness.Click(Draw, FrameHarness.Center(EnumDropdownTests.Find(harness, "/add/button")!));
        harness.Frame(Draw);
        Assert.NotNull(EnumDropdownTests.Find(harness, "/add/list/0"));
        Assert.Null(EnumDropdownTests.Find(harness, "/add/list/1"));
    }

    [Fact]
    public void ProviderIsReadOncePerFrameAndChangesReachTheNextFrame()
    {
        using var harness = new FrameHarness(600, 500);
        var model = new Live();
        var field = FormField.ForMember(typeof(Live).GetProperty(nameof(Live.Picks))!, model, new FormOptions());
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.FormField(field, "picks", context);

        harness.Frame(Draw);
        var reads = model.Reads;
        harness.Frame(Draw);
        Assert.Equal(reads + 1, model.Reads);

        model.Available = [1, 2, 3, 4];
        harness.Frame(Draw);
        PickChoice(harness, Draw, "/add/list/2");

        Assert.Equal([1, 4], model.Picks);
        Assert.Equal(4, Assert.Single(model.Changes).NewValue);
    }

    /// <summary>Opens the add picker, clicks one of its choices and lets the pick apply.</summary>
    static void PickChoice(FrameHarness harness, Action<Gui> draw, string choice)
    {
        harness.Click(draw, FrameHarness.Center(EnumDropdownTests.Find(harness, "/add/button")!));
        harness.Frame(draw);
        harness.Click(draw, FrameHarness.Center(EnumDropdownTests.Find(harness, choice)!));
        harness.Frame(draw);
    }

    /// <summary>A list whose options are read from the instance, so a test can change the provider between frames.</summary>
    sealed class Live
    {
        [ValueDropdown(nameof(Choices), DrawDropdownForListElements = false, IsUniqueList = true)]
        [OnCollectionChanged(nameof(OnChanged))]
        public List<int> Picks { get; set; } = [1];

        public List<int> Available { get; set; } = [1, 2, 3];

        public List<CollectionChange> Changes { get; } = [];

        public int Reads { get; private set; }

        public IEnumerable<ValueOption<int>> Choices()
        {
            Reads++;
            return Available.Select(static value => new ValueOption<int>($"Option {value}", value));
        }

        void OnChanged(CollectionChange change) => Changes.Add(change);
    }

    static CollectionField SharedCollection(List<FormFailure> failures, params Observed[] owners) =>
        CollectionField.TryCreate(FormField.Combine(owners.Select(owner => FormField.ForMember(
            typeof(Observed).GetProperty(nameof(Observed.Picks))!, owner,
            new FormOptions { FailureReporter = failure => failures.Add(failure) }))))!;

    sealed class Observed
    {
        [ValueDropdown(nameof(Options), DrawDropdownForListElements = false, IsUniqueList = true)]
        [OnCollectionChanged(nameof(OnChanged))]
        public List<int> Picks { get; set; } = [];

        public List<CollectionChange> Changes { get; } = [];

        public static IEnumerable<ValueOption<int>> Options() => [new("One", 1), new("Two", 2), new("Three", 3), new("Four", 4)];

        void OnChanged(CollectionChange change) => Changes.Add(change);
    }
}
