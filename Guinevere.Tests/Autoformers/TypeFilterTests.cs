using Autoformers;
using Guinevere.Tests.Controls;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Verifies filtered runtime type selection and its normal form mutation path.</summary>
public sealed class TypeFilterTests
{
    interface INode { }

    struct StructNode : INode;

    sealed class FirstNode : INode
    {
        public FirstNode() { }
        public int Value { get; set; }
    }

    sealed class SecondNode : INode
    {
        public SecondNode() { }
        public int Value { get; set; }
    }

    abstract class AbstractNode : INode
    {
        protected AbstractNode() { }
    }

    sealed class NoDefaultConstructor : INode
    {
        public NoDefaultConstructor(int value) => _ = value;
    }

    sealed class Model
    {
        public int Changed { get; private set; }

        [TypeFilter(typeof(FirstNode), typeof(SecondNode), typeof(AbstractNode), typeof(NoDefaultConstructor)),
         OnValueChanged(nameof(OnChanged))]
        public INode? Node { get; set; }

        public void OnChanged() => Changed++;
    }

    sealed class ProviderModel
    {
        public int Version { get; set; }
        public IEnumerable<Type> TypeProperty => Version == 0
            ? [typeof(FirstNode), typeof(SecondNode)]
            : [typeof(SecondNode)];
        public INode? FromField { get; set; }
        [TypeFilter(nameof(TypeProperty))] public INode? FromProperty { get; set; }
        [TypeFilter(nameof(GetTypes)), OnValueChanged(nameof(OnChanged))]
        public INode? FromMethod { get; set; }
        public int Changed { get; private set; }
        public int Calls { get; private set; }
        public IEnumerable<Type> GetTypes()
        {
            Calls++;
            return [typeof(FirstNode), typeof(SecondNode)];
        }
        public void OnChanged() => Changed++;
    }

    sealed class FieldProviderModel
    {
        [TypeFilter(nameof(Types))] public INode? Node { get; set; }
        public IEnumerable<Type> Types = [typeof(FirstNode)];
    }

    sealed class NonInlineModel
    {
        [TypeFilter(typeof(FirstNode)), InlineEditor(false)] public INode? Node { get; set; }
    }

    sealed class StructModel
    {
        [TypeFilter(typeof(StructNode))] public INode? Node { get; set; }
    }

    [Fact]
    public void TypeChoiceCreatesAllowedValueAndUsesFieldNotifications()
    {
        var model = new Model();
        var notifications = 0;
        var field = Field(model, new FormOptions { MutationNotifier = _ => notifications++ });

        Assert.Equal([typeof(FirstNode), typeof(SecondNode)], field.SelectableTypes(null));
        Assert.True(field.SelectType(typeof(FirstNode)));
        Assert.IsType<FirstNode>(model.Node);
        Assert.Equal(1, model.Changed);
        Assert.Equal(1, notifications);
        Assert.False(field.SelectType(typeof(AbstractNode)));
    }

    [Fact]
    public void TypeChoiceRemainsAvailableWhenInlineEditingIsDisabled()
    {
        var target = new NonInlineModel();
        var field = FormField.ForMember(typeof(NonInlineModel).GetProperty(nameof(NonInlineModel.Node))!, target);

        Assert.True(field.HasTypeFilter);
        Assert.False(field.AllowsInlineType(typeof(FirstNode)));
        Assert.True(field.SelectType(typeof(FirstNode)));
        Assert.IsType<FirstNode>(target.Node);
    }

    [Fact]
    public void TypeChoiceCanCreateAValueTypeWithoutAnExplicitConstructor()
    {
        var target = new StructModel();
        var field = FormField.ForMember(typeof(StructModel).GetProperty(nameof(StructModel.Node))!, target);

        Assert.Contains(typeof(StructNode), field.SelectableTypes(null));
        Assert.True(field.SelectType(typeof(StructNode)));
        Assert.IsType<StructNode>(target.Node);
    }

    [Fact]
    public void ReadOnlyFieldOffersNoTypeChoicesAndRejectsSelection()
    {
        var model = new Model();
        var field = Field(model, new FormOptions { ReadOnly = true });

        Assert.Empty(field.SelectableTypes(null));
        Assert.False(field.SelectType(typeof(FirstNode)));
        Assert.Null(model.Node);
    }

    [Fact]
    public void ReadOnlyDynamicTypeFilterStillAllowsExistingValueToExpand()
    {
        var model = new ProviderModel { FromProperty = new FirstNode() };
        var field = FormField.ForMember(typeof(ProviderModel).GetProperty(nameof(ProviderModel.FromProperty))!, model,
            new FormOptions { ReadOnly = true });

        Assert.Empty(field.SelectableTypes(null));
        Assert.True(field.AllowsInlineType(typeof(FirstNode)));
    }

    [Fact]
    public void TypeChoiceCreatesDistinctValuesForEverySelectedOwner()
    {
        var first = new Model();
        var second = new Model();
        var property = typeof(Model).GetProperty(nameof(Model.Node))!;
        var field = FormField.Combine([FormField.ForMember(property, first), FormField.ForMember(property, second)]);

        Assert.True(field.SelectType(typeof(SecondNode)));
        Assert.IsType<SecondNode>(first.Node);
        Assert.IsType<SecondNode>(second.Node);
        Assert.NotSame(first.Node, second.Node);
        Assert.Equal(1, first.Changed);
        Assert.Equal(1, second.Changed);
    }

    [Fact]
    public void TypeFilterDropdownWorksForNullValueAndRespectsHostInlinePolicy()
    {
        using var harness = new FrameHarness(600, 500);
        var model = new Model();
        var field = Field(model);
        var context = new FormRenderContext { CanInline = type => type != typeof(SecondNode) };
        void Draw(Gui gui) => gui.FormField(field, "node", context);

        harness.Frame(Draw);
        Assert.NotNull(EnumDropdownTests.Find(harness, "/type/value/button"));
        EnumDropdownTests.Click(harness, Draw, "/type/value/button");
        Assert.NotNull(EnumDropdownTests.Find(harness, "/type/value/list/0"));
        Assert.Null(EnumDropdownTests.Find(harness, "/type/value/list/1"));
        EnumDropdownTests.Click(harness, Draw, "/type/value/list/0");

        Assert.IsType<FirstNode>(model.Node);
        Assert.NotNull(EnumDropdownTests.Find(harness, "/body"));
    }

    [Fact]
    public void NamedFieldPropertyAndMethodProvidersRefreshChoicesAndWriteNormally()
    {
        var provider = new ProviderModel();
        var fieldField = FormField.ForMember(typeof(FieldProviderModel).GetProperty(nameof(FieldProviderModel.Node))!,
            new FieldProviderModel());
        var property = FormField.ForMember(typeof(ProviderModel).GetProperty(nameof(ProviderModel.FromProperty))!, provider);
        var method = FormField.ForMember(typeof(ProviderModel).GetProperty(nameof(ProviderModel.FromMethod))!, provider);

        Assert.Equal([typeof(FirstNode)], fieldField.SelectableTypes(null));
        Assert.Equal([typeof(FirstNode), typeof(SecondNode)], property.SelectableTypes(null));
        Assert.Equal([typeof(FirstNode), typeof(SecondNode)], method.SelectableTypes(null));
        Assert.True(method.SelectType(typeof(SecondNode)));
        Assert.IsType<SecondNode>(provider.FromMethod);
        Assert.Equal(1, provider.Changed);
        provider.Version = 1;
        Assert.Equal([typeof(SecondNode)], property.SelectableTypes(null));
        Assert.True(provider.Calls >= 2);
    }

    [Fact]
    public void NamedProviderFailuresAreReportedAndReturnNoChoices()
    {
        var failures = new List<FormFailure>();
        var member = typeof(ThrowingProviderModel).GetProperty(nameof(ThrowingProviderModel.Node))!;
        var field = FormField.ForMember(member, new ThrowingProviderModel(), new FormOptions
        {
            FailureReporter = failures.Add,
        });

        Assert.Empty(field.SelectableTypes(null));
        Assert.Contains(failures, static failure => failure.Kind == FormFailureKind.Read
            && failure.Member == nameof(ThrowingProviderModel.GetTypes));
    }

    sealed class ThrowingProviderModel
    {
        [TypeFilter(nameof(GetTypes))] public INode? Node { get; set; }
        public IEnumerable<Type> GetTypes() => throw new InvalidOperationException("provider failed");
    }

    [Fact]
    public void NamedProvidersExposeOnlyTypesCommonToAllOwners()
    {
        var first = new FieldProviderModel();
        var second = new FieldProviderModel { Types = [typeof(FirstNode), typeof(SecondNode)] };
        var member = typeof(FieldProviderModel).GetProperty(nameof(FieldProviderModel.Node))!;
        var field = FormField.Combine([FormField.ForMember(member, first), FormField.ForMember(member, second)]);

        Assert.Equal([typeof(FirstNode)], field.SelectableTypes(null));
        Assert.True(field.SelectType(typeof(FirstNode)));
        Assert.IsType<FirstNode>(first.Node);
        Assert.IsType<FirstNode>(second.Node);
        Assert.NotSame(first.Node, second.Node);
    }

    static FormField Field(Model model, FormOptions? options = null) =>
        FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Node))!, model, options);
}
