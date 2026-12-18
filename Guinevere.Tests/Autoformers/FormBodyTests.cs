using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class FormBodyTests
{
    sealed class Grouped
    {
        [BoxGroup("Box")] public int Inside = 1;
        public int Outside = 2;

        [Button]
        public void Reset() => Inside = 0;
    }

    [Fact]
    public void BodyDrawsGroupsAndActionsAndDecoratesEveryField()
    {
        using var harness = new FrameHarness(600, 400);
        var decorated = new List<string>();
        var translated = new List<string>();
        var context = new FormRenderContext
        {
            FieldDecorator = (_, field, _, draw) =>
            {
                decorated.Add(field.Name);
                draw();
            },
            Translate = source =>
            {
                translated.Add(source);
                return source;
            },
        };
        var section = FormBuilder.Build(new Grouped()).Sections[0];

        harness.Frame(gui => gui.FormBody(section, "body", context));

        Assert.Contains("Inside", decorated);
        Assert.Contains("Outside", decorated);
        Assert.Contains("Reset", translated);
    }
}
