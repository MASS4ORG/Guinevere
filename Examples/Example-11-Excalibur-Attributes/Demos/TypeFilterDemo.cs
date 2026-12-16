using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates choosing the runtime type of a nested object.</summary>
public sealed class TypeFilterDemo
{
    /// <summary>A shape the form can build.</summary>
    public interface IShape;

    /// <summary>A round shape.</summary>
    public sealed class Circle : IShape
    {
        /// <summary>The radius in units.</summary>
        public float Radius { get; set; } = 1f;
    }

    /// <summary>A square shape.</summary>
    public sealed class Square : IShape
    {
        /// <summary>The side length in units.</summary>
        public float Side { get; set; } = 2f;
    }

    /// <summary>The types the form may build.</summary>
    public IEnumerable<Type> ShapeTypes => [typeof(Circle), typeof(Square)];

    /// <summary>The picker sits on its own row above the nested form.</summary>
    [TypeFilter(nameof(ShapeTypes), DropdownTitle = "Shape type")]
    public IShape? Shape { get; set; } = new Circle();

    /// <summary>The picker sits in the nested form's heading.</summary>
    [TypeFilter(typeof(Circle), typeof(Square), DrawValueNormally = true)]
    public IShape? Inline { get; set; } = new Square();

    /// <summary>Every element gets its own type picker.</summary>
    [TypeFilter(typeof(Circle), typeof(Square))]
    public List<IShape?> Shapes { get; set; } = [new Circle(), new Square()];
}
