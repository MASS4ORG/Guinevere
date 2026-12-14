using Autoformers;
using Guinevere.Tests.Controls;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Verifies ValueDropdown applied to list elements, with its unique and exclude-existing policies.</summary>
public sealed class ValueDropdownCollectionTests
{
    sealed class Model
    {
        [ValueDropdown(nameof(Options))] public List<int> Plain { get; set; } = [1, 2];
        [ValueDropdown(nameof(Options), IsUniqueList = true)] public List<int> Unique { get; set; } = [1, 2];
        [ValueDropdown(nameof(Options), ExcludeExistingValuesInList = true)] public List<int> Exclusive { get; set; } = [1, 2];
        public static IEnumerable<ValueOption<int>> Options() => [new("One", 1), new("Two", 2), new("Three", 3)];
    }

    static FormField Field(Model target, string name, List<FormFailure>? failures = null) =>
        FormField.ForMember(typeof(Model).GetProperty(name)!, target,
            new FormOptions { FailureReporter = failure => failures?.Add(failure) });

    static CollectionField Collection(FormField field) => CollectionField.TryCreate(field)!;

    [Fact]
    public void ListFieldIsAGroupAndEachElementGetsTheProviderOptions()
    {
        var field = Field(new Model(), nameof(Model.Plain));
        var collection = Collection(field);
        var entries = collection.Entries();

        Assert.False(field.HasValueDropdown);
        Assert.Equal(2, entries.Count);
        Assert.All(entries, static entry => Assert.True(entry.HasValueDropdown));
        Assert.Equal([1, 2, 3], entries[0].ValueOptions().Select(static option => option.Value));
        Assert.Equal([1, 2, 3], entries[1].ValueOptions().Select(static option => option.Value));
    }

    [Fact]
    public void ExcludeExistingHidesValuesHeldByOtherElementsButKeepsTheOwnValue()
    {
        var model = new Model();
        var entries = Collection(Field(model, nameof(Model.Exclusive))).Entries();

        Assert.Equal([1, 3], entries[0].ValueOptions().Select(static option => option.Value));
        Assert.Equal([2, 3], entries[1].ValueOptions().Select(static option => option.Value));

        model.Exclusive = [3, 3];
        var refreshed = Collection(Field(model, nameof(Model.Exclusive))).Entries();
        Assert.Equal([1, 2], refreshed[0].ValueOptions().Select(static option => option.Value));
    }

    [Fact]
    public void UniqueListRefusesAPickThatDuplicatesAnotherElementAndReportsIt()
    {
        var model = new Model();
        var failures = new List<FormFailure>();
        var entries = Collection(Field(model, nameof(Model.Unique), failures)).Entries();

        Assert.False(entries[0].SetValue(2));
        Assert.Equal([1, 2], model.Unique);
        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);

        Assert.True(entries[0].SetValue(3));
        Assert.Equal([3, 2], model.Unique);
        Assert.Single(failures);
    }

    [Fact]
    public void UniqueListAllowsAnyValueNoOtherElementHolds()
    {
        var model = new Model();
        var entries = Collection(Field(model, nameof(Model.Unique))).Entries();

        Assert.True(entries[1].SetValue(3));
        Assert.Equal([1, 3], model.Unique);
    }

    [Fact]
    public void PlainListDropdownAllowsDuplicates()
    {
        var model = new Model();
        var entries = Collection(Field(model, nameof(Model.Plain))).Entries();

        Assert.True(entries[0].SetValue(2));
        Assert.Equal([2, 2], model.Plain);
    }

    [Fact]
    public void UniqueListAddPicksTheFirstOptionItDoesNotHold()
    {
        var model = new Model();
        var collection = Collection(Field(model, nameof(Model.Unique)));

        Assert.True(collection.Add());
        Assert.Equal([1, 2, 3], model.Unique);
    }

    [Fact]
    public void UniqueListAddRefusesWithoutMutatingWhenEveryOptionIsHeld()
    {
        var model = new Model { Unique = [1, 2, 3] };
        var failures = new List<FormFailure>();
        var collection = Collection(Field(model, nameof(Model.Unique), failures));

        Assert.False(collection.Add());
        Assert.Equal([1, 2, 3], model.Unique);
        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);
    }

    [Fact]
    public void MultiSelectedUniqueEntryWritesNoOwnerWhenAnyOwnerRefuses()
    {
        var first = new Observed { Picks = [1, 2] };
        var second = new Observed { Picks = [3, 4] };
        var failures = new List<FormFailure>();
        var entries = SharedCollection(failures, first, second).Entries();

        Assert.False(entries[0].SetValue(2));
        Assert.Equal([1, 2], first.Picks);
        Assert.Equal([3, 4], second.Picks);
        Assert.Empty(first.Changes);
        Assert.Empty(second.Changes);
        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);
    }

    [Fact]
    public void MultiSelectedUniqueEntryNotifiesOnlyOwnersWhoseValueChanged()
    {
        var first = new Observed { Picks = [1, 2] };
        var second = new Observed { Picks = [3, 4] };
        var entries = SharedCollection([], first, second).Entries();

        Assert.True(entries[0].SetValue(3));
        Assert.Equal([3, 2], first.Picks);
        Assert.Equal([3, 4], second.Picks);
        Assert.Equal(CollectionChangeKind.ItemEdit, Assert.Single(first.Changes).Kind);
        Assert.Empty(second.Changes);
    }

    [Fact]
    public void SharedUniqueAddGivesEachOwnerAnOptionItDoesNotHoldAndNotifiesEach()
    {
        var first = new Observed { Picks = [1, 2] };
        var second = new Observed { Picks = [3, 4] };

        Assert.True(SharedCollection([], first, second).Add());

        Assert.Equal([1, 2, 3], first.Picks);
        Assert.Equal([3, 4, 1], second.Picks);
        Assert.Equal(3, Assert.Single(first.Changes).NewValue);
        Assert.Equal(1, Assert.Single(second.Changes).NewValue);
    }

    [Fact]
    public void SharedUniqueAddChangesNoOwnerWhenAnyOwnerHasNoOptionLeft()
    {
        var first = new Observed { Picks = [1] };
        var second = new Observed { Picks = [1, 2, 3] };
        var failures = new List<FormFailure>();

        Assert.False(SharedCollection(failures, first, second).Add());

        Assert.Equal([1], first.Picks);
        Assert.Equal([1, 2, 3], second.Picks);
        Assert.Empty(first.Changes);
        Assert.Empty(second.Changes);
        Assert.Single(failures);
    }

    [Fact]
    public void EachListElementRendersItsOwnDropdownWhileTheListStaysAGroup()
    {
        using var harness = new FrameHarness(600, 500);
        var model = new Model();
        var field = Field(model, nameof(Model.Plain));
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.FormField(field, "picks", context);

        harness.Frame(Draw);

        var buttons = MultiDropdownTests.Nodes(harness.Gui.RootNode!)
            .Where(static node => node.Id.EndsWith("/value/button", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(2, buttons.Length);
        Assert.Contains(buttons, static node => node.Id.Contains("entry0", StringComparison.Ordinal));
        Assert.Contains(buttons, static node => node.Id.Contains("entry1", StringComparison.Ordinal));
    }

    [Fact]
    public void SharedUniqueAddKeepsEachOwnerValueChosenBeforeAnyWriteWhenTheProviderChanges()
    {
        Scripted.Reads = new Queue<int[]>([[3, 4], [3, 4], [1, 2]]);
        var first = new Scripted { Picks = [1, 2] };
        var second = new Scripted { Picks = [1, 2] };

        Assert.True(SharedScripted(first, second).Add());

        Assert.Equal([1, 2, 3], first.Picks);
        Assert.Equal([1, 2, 3], second.Picks);
    }

    [Fact]
    public void SharedUniqueAddRefusedByALaterOwnerWritesNoOwnerWhenTheProviderChanges()
    {
        Scripted.Reads = new Queue<int[]>([[3, 4], [1, 2, 3]]);
        var first = new Scripted { Picks = [1, 2] };
        var second = new Scripted { Picks = [1, 2, 3] };
        var failures = new List<FormFailure>();

        Assert.False(SharedScripted(first, second, failures).Add());

        Assert.Equal([1, 2], first.Picks);
        Assert.Equal([1, 2, 3], second.Picks);
        Assert.Empty(first.Changes);
        Assert.Empty(second.Changes);
        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);
    }

    static CollectionField SharedScripted(Scripted first, Scripted second, List<FormFailure>? failures = null) =>
        CollectionField.TryCreate(FormField.Combine([
            FormField.ForMember(typeof(Scripted).GetProperty(nameof(Scripted.Picks))!, first,
                new FormOptions { FailureReporter = failure => failures?.Add(failure) }),
            FormField.ForMember(typeof(Scripted).GetProperty(nameof(Scripted.Picks))!, second,
                new FormOptions { FailureReporter = failure => failures?.Add(failure) }),
        ]))!;

    /// <summary>Its provider returns each scripted option set in turn, then keeps returning the last one.</summary>
    sealed class Scripted
    {
        public static Queue<int[]> Reads { get; set; } = new();

        [ValueDropdown(nameof(Options), IsUniqueList = true)]
        [OnCollectionChanged(nameof(OnChanged))]
        public List<int> Picks { get; set; } = [];

        public List<CollectionChange> Changes { get; } = [];

        public static IEnumerable<ValueOption<int>> Options()
        {
            var values = Reads.Count > 1 ? Reads.Dequeue() : Reads.Peek();
            return values.Select(static value => new ValueOption<int>(value.ToString(), value));
        }

        void OnChanged(CollectionChange change) => Changes.Add(change);
    }

    static CollectionField SharedCollection(List<FormFailure> failures, params Observed[] owners) =>
        CollectionField.TryCreate(FormField.Combine(owners.Select(owner => FormField.ForMember(
            typeof(Observed).GetProperty(nameof(Observed.Picks))!, owner,
            new FormOptions { FailureReporter = failure => failures.Add(failure) }))))!;

    sealed class Observed
    {
        [ValueDropdown(nameof(Options), IsUniqueList = true)]
        [OnCollectionChanged(nameof(OnChanged))]
        public List<int> Picks { get; set; } = [];

        public List<CollectionChange> Changes { get; } = [];

        public static IEnumerable<ValueOption<int>> Options() => [new("One", 1), new("Two", 2), new("Three", 3)];

        void OnChanged(CollectionChange change) => Changes.Add(change);
    }
}
