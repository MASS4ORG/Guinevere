using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class ValueDropdownPlainOptionsTests
{
    [Fact]
    public void NamedFieldsAndStaticMethodsCanProvidePlainValues()
    {
        var target = new Model();
        var fields = FormBuilder.Build(target).Sections.Single().Fields.ToDictionary(static field => field.Name);

        Assert.Equal([1, 2], fields[nameof(Model.Number)].ValueOptions().Select(static option => option.Value));
        Assert.Equal(["one", "two"], fields[nameof(Model.Text)].ValueOptions().Select(static option => option.Label));
        target.Numbers = [3];
        Assert.Equal([3], fields[nameof(Model.Number)].ValueOptions().Select(static option => option.Value));
    }

    [Fact]
    public void UntypedProviderRejectsValuesOfTheWrongType()
    {
        var target = new Model();
        var failures = new List<FormFailure>();
        var field = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Untyped))!, target,
            new FormOptions { FailureReporter = failures.Add });

        Assert.Equal([1, 2], field.ValueOptions().Select(static option => option.Value));
        target.UntypedOptions = new System.Collections.ArrayList { "wrong" };
        Assert.Empty(field.ValueOptions());
        Assert.Equal(FormFailureKind.Read, Assert.Single(failures).Kind);
    }

    sealed class Model
    {
        public int[] Numbers = [1, 2];
        [ValueDropdown(nameof(Numbers))] public int Number { get; set; }
        [ValueDropdown(nameof(TextOptions))] public string Text { get; set; } = "";
        static string[] TextOptions() => ["one", "two"];
        public System.Collections.IEnumerable UntypedOptions = new System.Collections.ArrayList { 1, 2 };
        [ValueDropdown(nameof(UntypedOptions))] public int Untyped { get; set; }
    }
}
