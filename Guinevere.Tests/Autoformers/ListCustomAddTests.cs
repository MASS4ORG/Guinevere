using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Verifies <c>[ListDrawerSettings(CustomAddFunction)]</c>: the add control appends the element a named owner method
/// returns, under the list's read-only, unique and multi-owner rules, and reports what it cannot use.
/// </summary>
public sealed class ListCustomAddTests
{
    sealed class Numbers
    {
        public int Calls { get; private set; }

        [ListDrawerSettings(CustomAddFunction = nameof(NextNumber))]
        public List<int> Values { get; set; } = [1, 2];

        int NextNumber()
        {
            Calls++;
            return Values.Count * 10;
        }
    }

    sealed class Item
    {
        public string Title { get; set; } = "";
    }

    sealed class Catalog
    {
        [ListDrawerSettings(CustomAddFunction = nameof(NewItem))]
        public List<Item> Items { get; set; } = [];

        Item NewItem() => new() { Title = $"Item {Items.Count + 1}" };
    }

    sealed class Picker
    {
        public int Calls { get; private set; }

        public int Next { get; set; }

        [ValueDropdown(nameof(Options), IsUniqueList = true)]
        [ListDrawerSettings(CustomAddFunction = nameof(Pick))]
        public List<int> Picks { get; set; } = [1, 2];

        public static IEnumerable<ValueOption<int>> Options() => [new("One", 1), new("Two", 2), new("Three", 3)];

        int Pick()
        {
            Calls++;
            return Next;
        }
    }

    sealed class PickerAddsByDropdown
    {
        [ValueDropdown(nameof(Options), DrawDropdownForListElements = false)]
        [ListDrawerSettings(CustomAddFunction = nameof(Pick))]
        public List<int> Picks { get; set; } = [1];

        public static IEnumerable<ValueOption<int>> Options() => [new("One", 1), new("Seven", 7)];

        static int Pick() => 7;
    }

    sealed class Misuse
    {
        [ListDrawerSettings(CustomAddFunction = nameof(Pick))]
        public int Scalar { get; set; }

        [ListDrawerSettings(CustomAddFunction = nameof(Pick))]
        public Dictionary<string, int> Map { get; set; } = [];

        static int Pick() => 1;
    }

    sealed class Broken
    {
        [ListDrawerSettings(CustomAddFunction = "Missing")]
        public List<int> Absent { get; set; } = [1];

        [ListDrawerSettings(CustomAddFunction = nameof(Text))]
        public List<int> Wrong { get; set; } = [1];

        [ListDrawerSettings(CustomAddFunction = nameof(Explode))]
        public List<int> Throws { get; set; } = [1];

        string Text() => "not an int";

        int Explode() => throw new InvalidOperationException("no element");
    }

    static CollectionField Collection<T>(T target, string name, List<FormFailure>? failures = null,
        bool readOnly = false) where T : class =>
        CollectionField.TryCreate(FormField.ForMember(typeof(T).GetProperty(name)!, target,
            new FormOptions { ReadOnly = readOnly, FailureReporter = failure => failures?.Add(failure) }))!;

    static CollectionField Shared(List<FormFailure> failures, params Picker[] owners) =>
        CollectionField.TryCreate(FormField.Combine(owners.Select(owner => FormField.ForMember(
            typeof(Picker).GetProperty(nameof(Picker.Picks))!, owner,
            new FormOptions { FailureReporter = failure => failures.Add(failure) }))))!;

    [Fact]
    public void AddAppendsTheValueTheOwnerMethodReturns()
    {
        var model = new Numbers();

        Assert.True(Collection(model, nameof(Numbers.Values)).Add());

        Assert.Equal([1, 2, 20], model.Values);
        Assert.Equal(1, model.Calls);
    }

    [Fact]
    public void AddBuildsReferenceElementsFromTheOwnerMethod()
    {
        var model = new Catalog();
        var collection = Collection(model, nameof(Catalog.Items));

        Assert.True(collection.Add());
        Assert.True(collection.Add());

        Assert.Equal(["Item 1", "Item 2"], model.Items.Select(static item => item.Title));
    }

    [Fact]
    public void ReadOnlyListRefusesTheAddWithoutCallingTheMethod()
    {
        var model = new Numbers();

        Assert.False(Collection(model, nameof(Numbers.Values), readOnly: true).Add());

        Assert.Equal(0, model.Calls);
        Assert.Equal([1, 2], model.Values);
    }

    [Fact]
    public void UniqueListAppendsAValueNoElementHolds()
    {
        var model = new Picker { Next = 3 };

        Assert.True(Collection(model, nameof(Picker.Picks)).Add());

        Assert.Equal([1, 2, 3], model.Picks);
    }

    [Fact]
    public void UniqueListRefusesAValueAnotherElementHoldsAndReportsIt()
    {
        var model = new Picker { Next = 2 };
        var failures = new List<FormFailure>();

        Assert.False(Collection(model, nameof(Picker.Picks), failures).Add());

        Assert.Equal([1, 2], model.Picks);
        Assert.Equal(1, model.Calls);
        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);
    }

    [Fact]
    public void SharedListAppendsEachOwnersOwnElement()
    {
        var first = new Picker { Picks = [1, 2], Next = 3 };
        var second = new Picker { Picks = [2, 3], Next = 1 };

        Assert.True(Shared([], first, second).Add());

        Assert.Equal([1, 2, 3], first.Picks);
        Assert.Equal([2, 3, 1], second.Picks);
    }

    [Fact]
    public void SharedListChangesNoOwnerWhenOneOwnersMethodReturnsAValueItHolds()
    {
        var first = new Picker { Picks = [1, 2], Next = 3 };
        var second = new Picker { Picks = [2, 3], Next = 3 };
        var failures = new List<FormFailure>();

        Assert.False(Shared(failures, first, second).Add());

        Assert.Equal([1, 2], first.Picks);
        Assert.Equal([2, 3], second.Picks);
        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);
    }

    [Fact]
    public void CustomAddTakesPrecedenceOverAnAddByDropdownPicker()
    {
        var model = new PickerAddsByDropdown();
        var collection = Collection(model, nameof(PickerAddsByDropdown.Picks));

        Assert.False(collection.AddsByDropdown);
        Assert.True(collection.Add());
        Assert.Equal([1, 7], model.Picks);
    }

    [Fact]
    public void ThrowingMethodIsReportedAsAReadFailureAndChangesNothing()
    {
        var model = new Broken();
        var failures = new List<FormFailure>();

        Assert.False(Collection(model, nameof(Broken.Throws), failures).Add());

        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Read, failure.Kind);
        Assert.Equal("Explode", failure.Member);
        Assert.Equal("no element", failure.Exception.Message);
        Assert.Equal([1], model.Throws);
    }

    [Fact]
    public void MissingAndMistypedMethodsAreReportedWhenBuiltAndRefuseTheAdd()
    {
        var model = new Broken();
        var failures = new List<FormFailure>();

        Assert.False(Collection(model, nameof(Broken.Absent), failures).Add());
        Assert.False(Collection(model, nameof(Broken.Wrong), failures).Add());

        Assert.Equal(2, failures.Count);
        Assert.All(failures, static failure => Assert.Equal(FormFailureKind.Read, failure.Kind));
        Assert.Equal(["Missing", "Text"], failures.Select(static failure => failure.Member));
        Assert.Equal([1], model.Absent);
        Assert.Equal([1], model.Wrong);
    }

    [Fact]
    public void CustomAddOnAScalarOrDictionaryIsReportedAsAPresentationFailure()
    {
        var failures = new List<FormFailure>();
        var model = new Misuse();
        var options = new FormOptions { FailureReporter = failure => failures.Add(failure) };

        FormField.ForMember(typeof(Misuse).GetProperty(nameof(Misuse.Scalar))!, model, options);
        FormField.ForMember(typeof(Misuse).GetProperty(nameof(Misuse.Map))!, model, options);

        Assert.Equal(2, failures.Count);
        Assert.All(failures, static failure => Assert.Equal(FormFailureKind.Presentation, failure.Kind));
    }

    [Fact]
    public void ResolutionIsCachedPerOwnerTypeAndElementType()
    {
        var first = CustomAddResolver.TryBind(typeof(Numbers), typeof(int), "NextNumber");

        Assert.NotNull(first.Create);
        Assert.Same(first, CustomAddResolver.TryBind(typeof(Numbers), typeof(int), "NextNumber"));
    }
}
