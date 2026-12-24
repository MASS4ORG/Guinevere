using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class ForAccessorsTests
{
    [Fact]
    public void GivenAttributesBoundAndDescribeTheValue()
    {
        var value = 5;
        var field = FormField.ForAccessors("Count", typeof(int), new object(), () => value, next =>
        {
            value = (int)next!;
            return true;
        }, [new MaxValueAttribute(10), new RangeAttribute(0, 100), new TooltipAttribute("How many")]);

        field.SetValue(50);

        Assert.Equal(10, value);
        Assert.Equal((0f, 100f), field.Range);
        Assert.Equal("How many", field.Attribute<TooltipAttribute>()?.Text);
        Assert.Equal("How many", FormField.Combine([field, field]).Attribute<TooltipAttribute>()?.Text);
    }
}
