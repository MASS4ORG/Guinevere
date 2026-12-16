using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public sealed class CollectionChangeTests
{
    [Fact]
    public void AddRemoveMoveAndItemEditReportUsefulContextOnce()
    {
        var target = new Owner { Values = [10, 20, 30] };
        var collection = Collection(target);

        Assert.True(collection.Add());
        Assert.Equal(new CollectionChange(CollectionChangeKind.Add, -1, 3, null, null, 0),
            target.Changes[^1]);
        Assert.True(collection.RemoveAt(1));
        Assert.Equal(new CollectionChange(CollectionChangeKind.RemoveIndex, 1, -1, null, 20, null),
            target.Changes[^1]);
        Assert.True(collection.Move(0, 1));
        Assert.Equal(new CollectionChange(CollectionChangeKind.Move, 0, 1, null, 10, 10),
            target.Changes[^1]);
        Assert.True(collection.Entries()[0].SetValue(42));
        Assert.Equal(new CollectionChange(CollectionChangeKind.ItemEdit, 0, 0, null, 30, 42),
            target.Changes[^1]);
        Assert.False(collection.Entries()[0].SetValue(42));
        Assert.Equal(4, target.Changes.Count);
    }

    [Fact]
    public void DictionaryEditsReportKeyBasedKinds()
    {
        var target = new MapOwner { Values = new Dictionary<string, int> { ["a"] = 1 } };
        var collection = CollectionField.TryCreate(FormField.ForMember(
            typeof(MapOwner).GetProperty(nameof(MapOwner.Values))!, target))!;

        Assert.True(collection.Entries()[0].SetValue(5));
        Assert.Equal(new CollectionChange(CollectionChangeKind.SetKey, -1, -1, "a", 1, 5), target.Changes[^1]);
        Assert.True(collection.Add());
        Assert.Equal(CollectionChangeKind.Add, target.Changes[^1].Kind);
        Assert.True(collection.RemoveAt(0));
        Assert.Equal(new CollectionChange(CollectionChangeKind.RemoveKey, 0, -1, "a", 5, null), target.Changes[^1]);
    }

    [Fact]
    public void SharedCollectionEditNotifiesOnlyOwnersWhoseMutationSucceeded()
    {
        var first = new Owner { Values = [1] };
        var second = new Owner { Values = [2] };
        var combined = FormField.Combine([Field(first), Field(second)]);
        var collection = CollectionField.TryCreate(combined)!;

        Assert.True(collection.Add());

        Assert.Single(first.Changes);
        Assert.Single(second.Changes);
        Assert.Equal(2, first.Values.Count);
        Assert.Equal(2, second.Values.Count);
    }

    [Fact]
    public void BeforeAndAfterCallbacksObserveTheCollectionAtEachStage()
    {
        var target = new BeforeAfterOwner();
        var field = FormField.ForMember(typeof(BeforeAfterOwner).GetProperty(nameof(BeforeAfterOwner.Values))!, target);
        var collection = CollectionField.TryCreate(field)!;

        Assert.True(collection.Add());

        Assert.Equal([0, 1], target.Counts);
    }

    [Fact]
    public void ReadOnlyAndFailedMutationsDoNotNotify()
    {
        var readOnly = new Owner { Values = [1] };
        var readOnlyCollection = CollectionField.TryCreate(Field(readOnly,
            new FormOptions { ReadOnly = true }))!;
        Assert.False(readOnlyCollection.Add());
        Assert.Empty(readOnly.Changes);

        var arrayOwner = new ArrayOwner { Values = [1] };
        var frozenArray = CollectionField.TryCreate(FormField.ForMember(
            typeof(ArrayOwner).GetProperty(nameof(ArrayOwner.Values))!, arrayOwner,
            new FormOptions { ReadOnly = true }))!;
        Assert.False(frozenArray.Add());
        Assert.Empty(arrayOwner.Changes);
    }

    [Fact]
    public void CollectionCallbacksBindOnlyTheSupportedParameterShapes()
    {
        var none = new NoArgumentOwner();
        Assert.True(CollectionOf(none).Add());
        Assert.Equal(1, none.Calls);

        var pair = new ObjectPairOwner { Values = [1] };
        Assert.True(CollectionOf(pair).Add());
        Assert.Same(pair.Values, pair.Received);

        Assert.Equal(FormFailureKind.Callback, Assert.Single(RejectedCallbackFailures<StringChangeOwner>()).Kind);
        Assert.Equal(FormFailureKind.Callback, Assert.Single(RejectedCallbackFailures<StringCollectionOwner>()).Kind);
        Assert.Equal(FormFailureKind.Callback, Assert.Single(RejectedCallbackFailures<ResultOwner>()).Kind);
        Assert.Equal(FormFailureKind.Callback, Assert.Single(RejectedCallbackFailures<GenericOwner>()).Kind);
        Assert.Equal(FormFailureKind.Callback, Assert.Single(RejectedCallbackFailures<ExtraParameterOwner>()).Kind);
        Assert.Equal(FormFailureKind.Callback, Assert.Single(RejectedCallbackFailures<AmbiguousOwner>()).Kind);
    }

    static FormField Field(Owner owner, FormOptions? options = null) =>
        FormField.ForMember(typeof(Owner).GetProperty(nameof(Owner.Values))!, owner, options);

    static CollectionField Collection(Owner owner) => CollectionField.TryCreate(Field(owner))!;

    static CollectionField CollectionOf<T>(T owner) where T : class =>
        CollectionField.TryCreate(FormField.ForMember(typeof(T).GetProperty(nameof(Owner.Values))!, owner))!;

    static List<FormFailure> RejectedCallbackFailures<T>() where T : class, new()
    {
        List<FormFailure> failures = [];
        FormField.ForMember(typeof(T).GetProperty(nameof(Owner.Values))!, new T(),
            new FormOptions { FailureReporter = failures.Add });
        return failures;
    }

    sealed class Owner
    {
        [OnCollectionChanged(nameof(OnChanged))]
        public List<int> Values { get; set; } = [];
        public List<CollectionChange> Changes { get; } = [];

        void OnChanged(CollectionChange change) => Changes.Add(change);
    }

    sealed class MapOwner
    {
        [OnCollectionChanged(nameof(OnChanged))]
        public Dictionary<string, int> Values { get; set; } = [];
        public List<CollectionChange> Changes { get; } = [];
        void OnChanged(CollectionChange change) => Changes.Add(change);
    }

    sealed class ArrayOwner
    {
        [OnCollectionChanged(nameof(OnChanged))]
        public int[] Values { get; set; } = [];
        public List<CollectionChange> Changes { get; } = [];
        void OnChanged(CollectionChange change) => Changes.Add(change);
    }

    sealed class BeforeAfterOwner
    {
        [OnCollectionChanged(nameof(Before), nameof(After))] public List<int> Values { get; set; } = [];
        public List<int> Counts { get; } = [];
        void Before(CollectionChange change, List<int> values) => Counts.Add(values.Count);
        void After(CollectionChange change, object values) => Counts.Add(((List<int>)values).Count);
    }

    sealed class NoArgumentOwner
    {
        [OnCollectionChanged(nameof(OnChanged))] public List<int> Values { get; set; } = [];
        public int Calls { get; private set; }
        void OnChanged() => Calls++;
    }

    sealed class ObjectPairOwner
    {
        [OnCollectionChanged(nameof(OnChanged))] public List<int> Values { get; set; } = [];
        public object? Received { get; private set; }
        void OnChanged(CollectionChange change, object values) => Received = values;
    }

    sealed class StringChangeOwner
    {
        [OnCollectionChanged(nameof(OnChanged))] public List<int> Values { get; set; } = [];
        void OnChanged(string change) => throw new InvalidOperationException("not bound");
    }

    sealed class StringCollectionOwner
    {
        [OnCollectionChanged(nameof(OnChanged))] public List<int> Values { get; set; } = [];
        void OnChanged(CollectionChange change, string values) => throw new InvalidOperationException("not bound");
    }

    sealed class ResultOwner
    {
        [OnCollectionChanged(nameof(OnChanged))] public List<int> Values { get; set; } = [];
        int OnChanged() => throw new InvalidOperationException("not bound");
    }

    sealed class GenericOwner
    {
        [OnCollectionChanged(nameof(OnChanged))] public List<int> Values { get; set; } = [];
        void OnChanged<T>() => throw new InvalidOperationException("not bound");
    }

    sealed class ExtraParameterOwner
    {
        [OnCollectionChanged(nameof(OnChanged))] public List<int> Values { get; set; } = [];
        void OnChanged(CollectionChange change, object values, int extra) =>
            throw new InvalidOperationException("not bound");
    }

    sealed class AmbiguousOwner
    {
        [OnCollectionChanged(nameof(OnChanged))] public List<int> Values { get; set; } = [];
        void OnChanged() => throw new InvalidOperationException("not bound");
        void OnChanged(CollectionChange change) => throw new InvalidOperationException("not bound");
    }
}
