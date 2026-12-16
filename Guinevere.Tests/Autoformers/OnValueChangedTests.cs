using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public sealed class OnValueChangedTests
{
    [Fact]
    public void CallbackRunsOnlyAfterAChangedValueIsWritten()
    {
        var target = new Settings();
        var field = Field(target, nameof(Settings.Value));

        Assert.True(field.SetValue(5));
        Assert.Equal([5], target.ObservedValues);
        Assert.False(field.SetValue(5));
        Assert.Equal([5], target.ObservedValues);
    }

    [Fact]
    public void CallbackReceivesOldAndNewValues()
    {
        var target = new ValuePairSettings { Value = 3 };
        var field = Field(target, nameof(ValuePairSettings.Value));

        Assert.True(field.SetValue(9));

        Assert.Equal((3, 9), target.Change);
    }

    [Fact]
    public void ClampedWriteThatLeavesTheValueUnchangedDoesNotRunTheCallback()
    {
        var target = new MinimumSettings();
        var field = Field(target, nameof(MinimumSettings.Value));

        Assert.False(field.SetValue(1));
        Assert.Equal(2, target.Value);
        Assert.Empty(target.ObservedValues);
    }

    [Fact]
    public void CallbackFailureIsReportedWithoutUndoingTheWrite()
    {
        List<FormFailure> failures = [];
        var target = new ThrowingCallback();
        var field = Field(target, nameof(ThrowingCallback.Value),
            new FormOptions { FailureReporter = failures.Add });

        Assert.True(field.SetValue(3));
        Assert.Equal(3, target.Value);
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Callback, failure.Kind);
        Assert.Equal(nameof(ThrowingCallback.Value), failure.Member);
        Assert.IsType<InvalidOperationException>(failure.Exception);
    }

    [Fact]
    public void InvalidCallbackIsReportedAndLeavesTheFieldEditable()
    {
        List<FormFailure> failures = [];
        var target = new InvalidCallback();
        var field = Field(target, nameof(InvalidCallback.Value),
            new FormOptions { FailureReporter = failures.Add });

        Assert.True(field.SetValue(3));
        Assert.Equal(3, target.Value);
        Assert.Equal(FormFailureKind.Callback, Assert.Single(failures).Kind);
    }

    [Fact]
    public void IncompatibleValueParametersAreReportedBeforeAnyWrite()
    {
        List<FormFailure> failures = [];
        var target = new IncompatibleCallback();
        var field = Field(target, nameof(IncompatibleCallback.Value), new FormOptions { FailureReporter = failures.Add });

        Assert.True(field.SetValue(3));
        Assert.Equal(3, target.Value);
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Callback, failure.Kind);
        Assert.IsType<InvalidOperationException>(failure.Exception);
        Assert.DoesNotContain("incorrect callback", failure.Exception.ToString());
    }

    [Fact]
    public void CombinedFieldsRunCallbacksOnceForEachSuccessfullyChangedOwner()
    {
        var first = new Settings();
        var second = new Settings();
        var combined = FormField.Combine([
            Field(first, nameof(Settings.Value)),
            Field(second, nameof(Settings.Value))
        ]);

        Assert.True(combined.SetValue(8));

        Assert.Equal([8], first.ObservedValues);
        Assert.Equal([8], second.ObservedValues);
    }

    [Fact]
    public void ProjectedValueRunsItsOwnerCallbackOnlyOnce()
    {
        var target = new VectorSettings();
        var field = Field(target, nameof(VectorSettings.Offset));
        var x = field.Project<Vector2, float>("X", static value => value.X,
            static (value, next) => new Vector2(next, value.Y));

        Assert.True(x.SetValue(12f));

        Assert.Equal(new Vector2(12, 2), target.Offset);
        Assert.Equal(1, target.ChangeCount);
    }

    [Fact]
    public void NestedStructWritebackRunsTheParentCallback()
    {
        var target = new StructOwner();
        var parent = Field(target, nameof(StructOwner.Value));
        var boxed = parent.GetValue()!;
        var childMember = typeof(InnerValue).GetProperty(nameof(InnerValue.Count))!;
        var child = FormField.ForMember(childMember, boxed,
            new FormOptions { MutationNotifier = value => parent.SetValue(value) });

        Assert.True(child.SetValue(7));

        Assert.Equal(7, target.Value.Count);
        Assert.Equal(14, target.Value.CallbackValue);
        Assert.Equal(1, target.ChangeCount);
    }

    [Fact]
    public void StaticCallbackRuns()
    {
        StaticSettings.Calls = 0;
        var field = Field(new StaticSettings(), nameof(StaticSettings.Value));

        Assert.True(field.SetValue(2));

        Assert.Equal(1, StaticSettings.Calls);
    }

    [Fact]
    public void InvokeOnInitializeRunsOncePerOwnerNoMatterHowOftenTheFormIsRebuilt()
    {
        var first = new InitializedSettings();
        var second = new InitializedSettings();

        FormBuilder.Build(first);
        FormBuilder.Build(first);
        FormBuilder.Build(second);

        Assert.Equal(1, first.Calls);
        Assert.Equal(1, second.Calls);
        Assert.Equal(0, first.Plain);
    }

    [Fact]
    public void IncludeChildrenRunsTheCallbackForNestedMemberEdits()
    {
        var target = new ParentSettings();
        var parent = Field(target, nameof(ParentSettings.Child));
        var child = FormField.ForMember(typeof(ChildSettings).GetProperty(nameof(ChildSettings.Count))!, target.Child,
            new FormOptions { MutationNotifier = _ => parent.Touch() });

        var shallowParent = Field(target, nameof(ParentSettings.Shallow));
        var shallowChild = FormField.ForMember(typeof(ChildSettings).GetProperty(nameof(ChildSettings.Count))!,
            target.Shallow, new FormOptions { MutationNotifier = _ => shallowParent.Touch() });

        Assert.True(child.SetValue(4));
        Assert.True(shallowChild.SetValue(4));

        Assert.Equal(1, target.ChildCalls);
        Assert.Equal(0, target.ShallowCalls);
    }

    [Fact]
    public void IncludeChildrenRunsTheCallbackForCollectionEdits()
    {
        var target = new ParentSettings { Items = [1] };
        var collection = CollectionField.TryCreate(Field(target, nameof(ParentSettings.Items)))!;

        Assert.True(collection.Add());
        Assert.True(collection.Entries()[0].SetValue(9));

        Assert.Equal(2, target.ItemCalls);
    }

    static FormField Field<T>(T target, string name, FormOptions? options = null) where T : class =>
        FormField.ForMember(typeof(T).GetProperty(name)!, target, options);

    sealed class StaticSettings
    {
        public static int Calls;

        [OnValueChanged(nameof(OnChanged))]
        public int Value { get; set; }

        static void OnChanged() => Calls++;
    }

    sealed class InitializedSettings
    {
        public int Calls { get; private set; }
        public int Plain { get; set; }

        [OnValueChanged(nameof(OnChanged), InvokeOnInitialize = true)]
        public int Value { get; set; }

        void OnChanged() => Calls++;
    }

    sealed class ChildSettings
    {
        public int Count { get; set; }
    }

    sealed class ParentSettings
    {
        public int ChildCalls { get; private set; }
        public int ShallowCalls { get; private set; }
        public int ItemCalls { get; private set; }

        [OnValueChanged(nameof(ChildChanged), true)]
        public ChildSettings Child { get; set; } = new();

        [OnValueChanged(nameof(ShallowChanged))]
        public ChildSettings Shallow { get; set; } = new();

        [OnValueChanged(nameof(ItemChanged), includeChildren: true)]
        public List<int> Items { get; set; } = [];

        void ChildChanged() => ChildCalls++;
        void ShallowChanged() => ShallowCalls++;
        void ItemChanged() => ItemCalls++;
    }

    sealed class Settings
    {
        public List<int> ObservedValues { get; } = [];

        [OnValueChanged(nameof(OnChanged))]
        public int Value { get; set; }

        void OnChanged() => ObservedValues.Add(Value);
    }

    sealed class ThrowingCallback
    {
        [OnValueChanged(nameof(OnChanged))]
        public int Value { get; set; }

        void OnChanged() => throw new InvalidOperationException("callback failure");
    }

    sealed class ValuePairSettings
    {
        public (int Old, int New) Change { get; private set; }

        [OnValueChanged(nameof(OnChanged))]
        public int Value { get; set; }

        void OnChanged(int oldValue, int newValue) => Change = (oldValue, newValue);
    }

    sealed class InvalidCallback
    {
        [OnValueChanged("Missing")]
        public int Value { get; set; }
    }

    sealed class IncompatibleCallback
    {
        [OnValueChanged(nameof(OnChanged))]
        public int Value { get; set; }

        void OnChanged(string oldValue, string newValue) => throw new InvalidOperationException("incorrect callback");
    }

    sealed class MinimumSettings
    {
        public List<int> ObservedValues { get; } = [];

        [MinValue(2), OnValueChanged(nameof(OnChanged))]
        public int Value { get; set; } = 2;

        void OnChanged() => ObservedValues.Add(Value);
    }

    sealed class VectorSettings
    {
        public int ChangeCount { get; private set; }

        [OnValueChanged(nameof(OnChanged))]
        public Vector2 Offset { get; set; } = new(1, 2);

        void OnChanged() => ChangeCount++;
    }

    struct InnerValue
    {
        public int CallbackValue { get; private set; }

        [OnValueChanged(nameof(OnCountChanged))]
        public int Count { get; set; }

        void OnCountChanged() => CallbackValue = Count * 2;
    }

    sealed class StructOwner
    {
        public int ChangeCount { get; private set; }

        [OnValueChanged(nameof(OnChanged))]
        public InnerValue Value { get; set; }

        void OnChanged() => ChangeCount++;
    }
}
