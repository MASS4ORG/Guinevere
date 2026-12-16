using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Verifies the owner-method forms of <c>[ListDrawerSettings]</c>: custom remove, a void custom add, copying the last
/// element, and the bounds a list passes to its elements.
/// </summary>
public sealed class ListOwnerMethodTests
{
    sealed class Removing
    {
        public List<string> Log { get; } = [];

        public List<CollectionChange> Changes { get; } = [];

        public bool Refuse { get; set; }

        [OnCollectionChanged(nameof(OnChanged))]
        [ListDrawerSettings(CustomRemoveIndexFunction = nameof(RemoveAtIndex))]
        public List<int> ByIndex { get; set; } = [10, 20, 30];

        [ListDrawerSettings(CustomRemoveElementFunction = nameof(RemoveElement))]
        public List<string> ByElement { get; set; } = ["a", "b"];

        [ListDrawerSettings(CustomRemoveIndexFunction = nameof(RemoveAtIndex), CustomRemoveElementFunction = nameof(Never))]
        public List<int> Both { get; set; } = [1, 2];

        [ListDrawerSettings(CustomRemoveIndexFunction = nameof(ReplaceArray))]
        public int[] Array { get; set; } = [1, 2, 3];

        void OnChanged(CollectionChange change) => Changes.Add(change);

        void RemoveAtIndex(int index)
        {
            Log.Add($"index {index}");
            if (!Refuse)
            {
                ByIndex.RemoveAt(index);
            }
        }

        void RemoveElement(string element)
        {
            Log.Add($"element {element}");
            ByElement.Remove(element);
        }

        void Never(int element) => Log.Add("element form");

        void ReplaceArray(int index) => Array = [.. Array.Where((_, position) => position != index)];
    }

    sealed class Broken
    {
        [ListDrawerSettings(CustomRemoveIndexFunction = "Missing")]
        public List<int> Absent { get; set; } = [1];

        [ListDrawerSettings(CustomRemoveIndexFunction = nameof(Wrong))]
        public List<int> WrongSignature { get; set; } = [1];

        [ListDrawerSettings(CustomRemoveIndexFunction = nameof(Explode))]
        public List<int> Throws { get; set; } = [1];

        [ListDrawerSettings(CustomRemoveIndexFunction = nameof(Explode))]
        public Dictionary<string, int> Map { get; set; } = [];

        void Wrong(string text) { }

        void Explode(int index) => throw new InvalidOperationException("no remove");
    }

    sealed class Adding
    {
        public List<CollectionChange> Changes { get; } = [];

        [OnCollectionChanged(nameof(OnChanged))]
        [ListDrawerSettings(CustomAddFunction = nameof(AddSeven))]
        public List<int> Sevens { get; set; } = [1];

        [ListDrawerSettings(CustomAddFunction = nameof(DoNothing))]
        public List<int> Idle { get; set; } = [1];

        [ListDrawerSettings(CustomAddFunction = nameof(Grow))]
        public int[] Fixed { get; set; } = [1];

        void OnChanged(CollectionChange change) => Changes.Add(change);

        void AddSeven() => Sevens.Add(7);

        void DoNothing() { }

        void Grow() => Fixed = [.. Fixed, 9];
    }

    sealed class Item : ICloneable
    {
        public string Name { get; set; } = "";

        public List<int> Tags { get; set; } = [];

        public object Clone() => new Item { Name = Name + " (copy)", Tags = Tags };
    }

    sealed class Plain
    {
        public string Name { get; set; } = "";

        public List<int> Tags { get; set; } = [];
    }

    sealed class Copying
    {
        [ListDrawerSettings(AddCopiesLastElement = true)]
        public List<int> Numbers { get; set; } = [4, 5];

        [ListDrawerSettings(AddCopiesLastElement = true)]
        public List<string> Words { get; set; } = [];

        [ListDrawerSettings(AddCopiesLastElement = true)]
        public List<Plain> Shallow { get; set; } = [new() { Name = "one", Tags = [1] }];

        [ListDrawerSettings(AddCopiesLastElement = true)]
        public List<Item> Cloned { get; set; } = [new() { Name = "item" }];

        [ListDrawerSettings(AddCopiesLastElement = true)]
        public int[] Fixed { get; set; } = [3];

        [ListDrawerSettings(AddCopiesLastElement = true, CustomAddFunction = nameof(Custom))]
        public List<int> WithCustom { get; set; } = [4];

        [ListDrawerSettings(AddCopiesLastElement = true)]
        public List<Throwing> Failing { get; set; } = [new()];

        static int Custom() => 99;
    }

    sealed class Throwing : ICloneable
    {
        public object Clone() => throw new InvalidOperationException("no copy");
    }

    sealed class Bounded
    {
        [Range(0, 10)]
        public List<int> Ranged { get; set; } = [5];

        [MinValue(2)]
        [MaxValue(8)]
        public int[] Limited { get; set; } = [5];

        [MinValue(0)]
        public List<string> Words { get; set; } = ["a"];
    }

    static CollectionField Collection<T>(T target, string name, List<FormFailure>? failures = null,
        bool readOnly = false) where T : class =>
        CollectionField.TryCreate(FormField.ForMember(typeof(T).GetProperty(name)!, target,
            new FormOptions { ReadOnly = readOnly, FailureReporter = failure => failures?.Add(failure) }))!;

    [Fact]
    public void RemoveByIndexCallsTheOwnerMethodInsteadOfTheDefaultRemove()
    {
        var model = new Removing();

        Assert.True(Collection(model, nameof(Removing.ByIndex)).RemoveAt(1));

        Assert.Equal(["index 1"], model.Log);
        Assert.Equal([10, 30], model.ByIndex);
        Assert.Equal(new CollectionChange(CollectionChangeKind.RemoveIndex, 1, -1, null, 20, null),
            Assert.Single(model.Changes));
    }

    [Fact]
    public void RemoveByElementPassesTheElement()
    {
        var model = new Removing();

        Assert.True(Collection(model, nameof(Removing.ByElement)).RemoveAt(1));

        Assert.Equal(["element b"], model.Log);
        Assert.Equal(["a"], model.ByElement);
    }

    [Fact]
    public void TheIndexFunctionWinsWhenBothAreNamed()
    {
        var model = new Removing();

        // The shared fixture method edits ByIndex, so the count of Both does not change and the call reports false.
        Assert.False(Collection(model, nameof(Removing.Both)).RemoveAt(0));

        Assert.Equal(["index 0"], model.Log);
    }

    [Fact]
    public void AMethodThatRemovesNothingIsNotAChange()
    {
        var model = new Removing { Refuse = true };

        Assert.False(Collection(model, nameof(Removing.ByIndex)).RemoveAt(0));

        Assert.Equal(["index 0"], model.Log);
        Assert.Equal([10, 20, 30], model.ByIndex);
        Assert.Empty(model.Changes);
    }

    [Fact]
    public void ReadOnlyListsNeverCallTheRemoveMethod()
    {
        var model = new Removing();

        Assert.False(Collection(model, nameof(Removing.ByIndex), readOnly: true).RemoveAt(0));

        Assert.Empty(model.Log);
    }

    [Fact]
    public void AnArrayTheMethodReplacesIsReadBackFromTheOwner()
    {
        var model = new Removing();

        Assert.True(Collection(model, nameof(Removing.Array)).RemoveAt(0));

        Assert.Equal([2, 3], model.Array);
    }

    [Fact]
    public void SharedOwnersEachCallTheirOwnMethod()
    {
        var first = new Removing();
        var second = new Removing();
        var shared = CollectionField.TryCreate(FormField.Combine(
            new[] { first, second }.Select(static owner => FormField.ForMember(
                typeof(Removing).GetProperty(nameof(Removing.ByIndex))!, owner))))!;

        Assert.True(shared.RemoveAt(0));

        Assert.Equal(["index 0"], first.Log);
        Assert.Equal(["index 0"], second.Log);
        Assert.Equal([20, 30], first.ByIndex);
        Assert.Equal([20, 30], second.ByIndex);
    }

    [Fact]
    public void UnboundRemoveNamesReportAtBuildAndRefuse()
    {
        var model = new Broken();
        var failures = new List<FormFailure>();

        Assert.False(Collection(model, nameof(Broken.Absent), failures).RemoveAt(0));
        Assert.False(Collection(model, nameof(Broken.WrongSignature), failures).RemoveAt(0));
        _ = Collection(model, nameof(Broken.Map), failures);

        Assert.Equal(3, failures.Count);
        Assert.Equal([1], model.Absent);
        Assert.Equal([1], model.WrongSignature);
    }

    [Fact]
    public void AThrowingRemoveMethodIsReportedAndLeavesTheListAlone()
    {
        var model = new Broken();
        var failures = new List<FormFailure>();

        Assert.False(Collection(model, nameof(Broken.Throws), failures).RemoveAt(0));

        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);
        Assert.Equal([1], model.Throws);
    }

    [Fact]
    public void ARemoveResolutionIsCachedPerOwnerType()
    {
        var first = CustomRemoveResolver.TryBind(typeof(Removing), null, nameof(Removing.ByIndex));

        Assert.Same(first, CustomRemoveResolver.TryBind(typeof(Removing), null, nameof(Removing.ByIndex)));
    }

    [Fact]
    public void AVoidAddFunctionAddsToTheListItself()
    {
        var model = new Adding();

        Assert.True(Collection(model, nameof(Adding.Sevens)).Add());

        Assert.Equal([1, 7], model.Sevens);
        Assert.Equal(new CollectionChange(CollectionChangeKind.Add, -1, 1, null, null, 7), Assert.Single(model.Changes));
    }

    [Fact]
    public void AVoidAddThatAddsNothingIsNotAChange()
    {
        var model = new Adding();

        Assert.False(Collection(model, nameof(Adding.Idle)).Add());

        Assert.Equal([1], model.Idle);
    }

    [Fact]
    public void AVoidAddMayReplaceAnArray()
    {
        var model = new Adding();

        Assert.True(Collection(model, nameof(Adding.Fixed)).Add());

        Assert.Equal([1, 9], model.Fixed);
    }

    [Fact]
    public void AddCopiesTheLastValueOrStringElement()
    {
        var model = new Copying();

        Assert.True(Collection(model, nameof(Copying.Numbers)).Add());
        Assert.True(Collection(model, nameof(Copying.Fixed)).Add());

        Assert.Equal([4, 5, 5], model.Numbers);
        Assert.Equal([3, 3], model.Fixed);
    }

    [Fact]
    public void AddOnAnEmptyListUsesTheDefaultElement()
    {
        var model = new Copying();

        Assert.True(Collection(model, nameof(Copying.Words)).Add());

        Assert.Equal([""], model.Words);
    }

    [Fact]
    public void AddCopiesReferenceElementsShallowly()
    {
        var model = new Copying();

        Assert.True(Collection(model, nameof(Copying.Shallow)).Add());

        Assert.Equal(2, model.Shallow.Count);
        Assert.NotSame(model.Shallow[0], model.Shallow[1]);
        Assert.Equal("one", model.Shallow[1].Name);
        Assert.Same(model.Shallow[0].Tags, model.Shallow[1].Tags);
    }

    [Fact]
    public void AddUsesCloneForCloneableElements()
    {
        var model = new Copying();

        Assert.True(Collection(model, nameof(Copying.Cloned)).Add());

        Assert.Equal("item (copy)", model.Cloned[1].Name);
    }

    [Fact]
    public void ACustomAddFunctionWinsOverCopyingTheLastElement()
    {
        var model = new Copying();

        Assert.True(Collection(model, nameof(Copying.WithCustom)).Add());

        Assert.Equal([4, 99], model.WithCustom);
    }

    [Fact]
    public void AFailingCloneIsReportedAndRefusesTheAdd()
    {
        var model = new Copying();
        var failures = new List<FormFailure>();

        Assert.False(Collection(model, nameof(Copying.Failing), failures).Add());

        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);
        Assert.Single(model.Failing);
    }

    [Fact]
    public void ClonerCopiesValuesStringsAndSharesNestedReferences()
    {
        var plain = new Plain { Name = "x", Tags = [1] };

        Assert.Equal(5, ValueCloner.Clone(5));
        Assert.Equal("s", ValueCloner.Clone("s"));
        Assert.Null(ValueCloner.Clone(null));
        var copy = Assert.IsType<Plain>(ValueCloner.Clone(plain));
        Assert.NotSame(plain, copy);
        Assert.Same(plain.Tags, copy.Tags);
    }

    [Fact]
    public void ElementsInheritRangeAndBoundsFromTheirList()
    {
        var model = new Bounded();
        var failures = new List<FormFailure>();

        var ranged = Collection(model, nameof(Bounded.Ranged), failures).Entries()[0];
        var limited = Collection(model, nameof(Bounded.Limited), failures).Entries()[0];

        Assert.Equal((0f, 10f), ranged.Range);
        Assert.Empty(failures);
        Assert.True(limited.SetValue(100));
        Assert.Equal([8], model.Limited);
        Assert.True(limited.SetValue(-4));
        Assert.Equal(2d, limited.Minimum);
        Assert.Equal(8d, limited.Maximum);
    }

    [Fact]
    public void BoundsOnAListOfANonNumericTypeAreReported()
    {
        var failures = new List<FormFailure>();

        var entry = Collection(new Bounded(), nameof(Bounded.Words), failures).Entries()[0];

        Assert.Equal(FormFailureKind.Validation, Assert.Single(failures).Kind);
        Assert.True(entry.IsReadOnly);
    }
}
