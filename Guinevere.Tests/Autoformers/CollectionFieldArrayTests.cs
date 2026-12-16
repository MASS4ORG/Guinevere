using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Verifies array resizing: an add or remove writes a replacement array through the owner's field, under the
/// owner's read-only, live-rule, validation, callback and multi-owner rules.
/// </summary>
public sealed class CollectionFieldArrayTests
{
    [Fact]
    public void AddReplacesTheArrayWithOneMoreDefaultEntry()
    {
        var target = new Strings();
        var before = target.Names;

        Assert.True(Collection(target, nameof(Strings.Names)).Add());

        Assert.Equal(["a", "b", ""], target.Names);
        Assert.NotSame(before, target.Names);
    }

    [Fact]
    public void RemoveAtReplacesTheArrayWithoutTheEntry()
    {
        var target = new Strings();

        Assert.True(Collection(target, nameof(Strings.Names)).RemoveAt(0));

        Assert.Equal(["b"], target.Names);
    }

    [Fact]
    public void ConsecutiveResizesOnOneCollectionBuildOnTheLatestArray()
    {
        var target = new Strings();
        var collection = Collection(target, nameof(Strings.Names));

        Assert.True(collection.Add());
        Assert.True(collection.Add());
        Assert.True(collection.RemoveAt(0));

        Assert.Equal(["b", "", ""], target.Names);
        Assert.Equal(3, collection.Count);
    }

    [Fact]
    public void EntryKeptAcrossAnAddWritesTheOwnersCurrentArray()
    {
        var target = new Strings();
        var collection = Collection(target, nameof(Strings.Names));
        var first = collection.Entries()[0];

        Assert.True(collection.Add());
        Assert.True(first.SetValue("z"));

        Assert.Equal(["z", "b", ""], target.Names);
    }

    [Fact]
    public void ReplacementRunsTheValueAndCollectionCallbacksOnce()
    {
        var target = new Watched();
        var before = target.Values;

        Assert.True(Collection(target, nameof(Watched.Values)).Add());

        var (oldValue, newValue) = Assert.Single(target.Replaced);
        Assert.Same(before, oldValue);
        Assert.Same(target.Values, newValue);
        var change = Assert.Single(target.Changes);
        Assert.Equal(CollectionChangeKind.Add, change.Kind);
        Assert.Equal(1, change.NewIndex);
        Assert.Equal(0, change.NewValue);
    }

    [Fact]
    public void ReadOnlyOwnerRefusesResizeWithoutWriting()
    {
        var target = new Strings();
        var frozen = Collection(target, nameof(Strings.Names), new FormOptions { ReadOnly = true });

        Assert.False(frozen.CanResize);
        Assert.False(frozen.Add());
        Assert.False(frozen.RemoveAt(0));
        Assert.Equal(["a", "b"], target.Names);
    }

    [Fact]
    public void ArrayPropertyWithoutASetterIsNotResizable()
    {
        var target = new Strings();
        var collection = Collection(target, nameof(Strings.Numbers));

        Assert.True(collection.IsReadOnly);
        Assert.False(collection.CanResize);
        Assert.False(collection.Add());
        Assert.Equal([1], target.Numbers);
    }

    [Fact]
    public void ResizeChecksTheOwnersRuleLive()
    {
        var target = new ConditionalOwner { CanEdit = true };
        var field = FormField.ForMember(typeof(ConditionalOwner).GetProperty(nameof(ConditionalOwner.Values))!, target)
            .EnableIf<ConditionalOwner>(static owner => owner.CanEdit);
        var collection = Assert.IsType<CollectionField>(CollectionField.TryCreate(field, readOnlyOverride: false));

        target.CanEdit = false;

        Assert.False(collection.Add());
        Assert.False(collection.RemoveAt(0));
        Assert.Equal([1], target.Values);
    }

    [Fact]
    public void SharedArraysEachAppendTheirOwnEntry()
    {
        var first = new Strings { Names = ["a"] };
        var second = new Strings { Names = ["b", "c"] };

        Assert.True(Shared(first, second).Add());

        Assert.Equal(["a", ""], first.Names);
        Assert.Equal(["b", "c", ""], second.Names);
    }

    [Fact]
    public void SharedRemoveDropsTheSameIndexFromEveryOwner()
    {
        var first = new Strings { Names = ["a", "b"] };
        var second = new Strings { Names = ["c", "d", "e"] };

        Assert.True(Shared(first, second).RemoveAt(1));

        Assert.Equal(["a"], first.Names);
        Assert.Equal(["c", "e"], second.Names);
    }

    [Fact]
    public void SharedAddRestoresEarlierOwnersWhenALaterWriteFails()
    {
        var first = new LockableStrings();
        var second = new LockableStrings { Locked = true };
        var failures = new List<FormFailure>();
        var options = new FormOptions { FailureReporter = failures.Add };
        var collection = CollectionField.TryCreate(FormField.Combine([
            FormField.ForMember(typeof(LockableStrings).GetProperty(nameof(LockableStrings.Names))!, first, options),
            FormField.ForMember(typeof(LockableStrings).GetProperty(nameof(LockableStrings.Names))!, second, options),
        ]))!;
        var original = first.Names;

        Assert.False(collection.Add());

        Assert.Same(original, first.Names);
        Assert.Equal(["a"], first.Names);
        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);
    }

    [Fact]
    public void RejectInvalidRefusesAnArrayReplacementThatFailsValidation()
    {
        var target = new RequiredStrings();
        var failures = new List<FormFailure>();
        var options = new FormOptions
        {
            ValidationPolicy = FormValidationPolicy.RejectInvalid,
            FailureReporter = failures.Add,
        };

        Assert.False(Collection(target, nameof(RequiredStrings.Names), options).RemoveAt(0));

        Assert.Equal(["x"], target.Names);
        Assert.Equal(FormFailureKind.Write, Assert.Single(failures).Kind);
    }

    [Fact]
    public void InformationalPolicyAllowsAnArrayReplacementThatFailsValidation()
    {
        var target = new RequiredStrings();

        Assert.True(Collection(target, nameof(RequiredStrings.Names)).RemoveAt(0));

        Assert.Empty(target.Names);
    }

    [Fact]
    public void MixedArrayAndListOwnersAreNotResizable()
    {
        var first = new Mixed { Values = new List<int> { 1 } };
        var second = new Mixed { Values = new[] { 2 } };
        var collection = CollectionField.TryCreate(FormField.Combine([
            FormField.ForMember(typeof(Mixed).GetProperty(nameof(Mixed.Values))!, first),
            FormField.ForMember(typeof(Mixed).GetProperty(nameof(Mixed.Values))!, second),
        ]))!;

        Assert.False(collection.CanResize);
        Assert.False(collection.Add());
        Assert.Equal([1], first.Values);
        Assert.Equal([2], second.Values);
    }

    [Fact]
    public void CustomAddAppendsTheMethodsElementToAnArray()
    {
        var target = new Custom();

        Assert.True(Collection(target, nameof(Custom.Names)).Add());

        Assert.Equal(["a", "custom"], target.Names);
        Assert.Equal(1, target.Calls);
    }

    [Fact]
    public void ReadOnlyArrayDoesNotCallTheCustomAdd()
    {
        var target = new Custom();

        Assert.False(Collection(target, nameof(Custom.Names), new FormOptions { ReadOnly = true }).Add());

        Assert.Equal(0, target.Calls);
        Assert.Equal(["a"], target.Names);
    }

    [Fact]
    public void MistypedCustomAddOnAnArrayIsReportedAndRefusesTheAdd()
    {
        var target = new MistypedCustom();
        var failures = new List<FormFailure>();

        Assert.False(Collection(target, nameof(MistypedCustom.Numbers),
            new FormOptions { FailureReporter = failures.Add }).Add());

        Assert.Equal(FormFailureKind.Read, Assert.Single(failures).Kind);
        Assert.Equal([1], target.Numbers);
    }

    [Fact]
    public void AddValueAppendsThePickedValueToAnArray()
    {
        var target = new ArrayPicker();
        var collection = Collection(target, nameof(ArrayPicker.Picks));

        Assert.True(collection.AddsByDropdown);
        Assert.True(collection.AddValue(7));

        Assert.Equal([1, 7], target.Picks);
    }

    static CollectionField Collection<T>(T target, string name, FormOptions? options = null) where T : class =>
        CollectionField.TryCreate(FormField.ForMember(typeof(T).GetMember(name)[0], target, options))!;

    static CollectionField Shared(params Strings[] owners) =>
        CollectionField.TryCreate(FormField.Combine(owners.Select(static owner =>
            FormField.ForMember(typeof(Strings).GetProperty(nameof(Strings.Names))!, owner))))!;

    sealed class Strings
    {
        public string[] Names { get; set; } = ["a", "b"];

        public int[] Numbers { get; } = [1];
    }

    sealed class Watched
    {
        [OnValueChanged(nameof(OnValue)), OnCollectionChanged(nameof(OnCollection))]
        public int[] Values { get; set; } = [1];

        public List<(int[] Old, int[] New)> Replaced { get; } = [];

        public List<CollectionChange> Changes { get; } = [];

        void OnValue(int[] oldValue, int[] newValue) => Replaced.Add((oldValue, newValue));

        void OnCollection(CollectionChange change) => Changes.Add(change);
    }

    sealed class ConditionalOwner
    {
        public bool CanEdit { get; set; }

        public int[] Values { get; set; } = [1];
    }

    sealed class LockableStrings
    {
        string[] _names = ["a"];

        public bool Locked { get; init; }

        public string[] Names
        {
            get => _names;
            set => _names = Locked ? throw new InvalidOperationException("locked") : value;
        }
    }

    sealed class RequiredStrings
    {
        [Required]
        public string[] Names { get; set; } = ["x"];
    }

    sealed class Mixed
    {
        public IList<int> Values { get; set; } = [];
    }

    sealed class Custom
    {
        public int Calls { get; private set; }

        [ListDrawerSettings(CustomAddFunction = nameof(NextName))]
        public string[] Names { get; set; } = ["a"];

        string NextName()
        {
            Calls++;
            return "custom";
        }
    }

    sealed class MistypedCustom
    {
        [ListDrawerSettings(CustomAddFunction = nameof(Text))]
        public int[] Numbers { get; set; } = [1];

        string Text() => "not an int";
    }

    sealed class ArrayPicker
    {
        [ValueDropdown(nameof(Options), DrawDropdownForListElements = false)]
        public int[] Picks { get; set; } = [1];

        public static IEnumerable<ValueOption<int>> Options() => [new("One", 1), new("Seven", 7)];
    }
}
