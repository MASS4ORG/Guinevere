namespace Autoformers;

/// <summary>
/// Type-level inspector information. Constructed once per member, independently of the inspected
/// object; live values and potentially throwing getters remain the responsibility of the form.
/// </summary>
public sealed class MemberMetadata
{
    static readonly ConditionalWeakTable<MemberInfo, Lazy<MemberMetadata>> Cache = new();

    readonly IReadOnlyList<Attribute> _attributes;
    readonly Lazy<Func<object, object?>> _read;

    MemberMetadata(MemberInfo member)
    {
        Member = member;
        ValueType = ValueTypeOf(member);
        _read = new Lazy<Func<object, object?>>(() => CompileGetter(member));
        _attributes = Array.AsReadOnly(Attribute.GetCustomAttributes(member, true));
        Label = ResolveLabel(member);
        InitializeAttributeViews();
        Priority = GetAttribute<SetOrderAttribute>()?.Priority ?? 0;
        IsReadOnly = GetAttribute<ReadOnlyAttribute>() is not null || !IsAssignable(member);
        IsStatic = member is FieldInfo { IsStatic: true } || member is PropertyInfo { GetMethod.IsStatic: true };
        IsVisible = IsShown(member);
    }

    void InitializeAttributeViews()
    {
        Visibility = Select(IsVisibilityAttribute);
        Layout = Select(IsLayoutAttribute);
        Validation = Select(IsValidationAttribute);
        RenderingHints = Select(IsRenderingHintAttribute);
    }

    /// <summary>A <c>$member</c> label resolves per frame in the renderer, so the static label is the member's name.</summary>
    string ResolveLabel(MemberInfo member) => GetAttribute<LabelTextAttribute>() is { } label
        && !label.Text.StartsWith('$')
            ? label.NicifyText ? FormField.Humanize(label.Text) : label.Text
            : FormField.Humanize(member.Name);

    /// <summary>Returns the shared metadata for a reflected member.</summary>
    public static MemberMetadata For(MemberInfo member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return Cache.GetValue(member, static key =>
            new Lazy<MemberMetadata>(() => new MemberMetadata(key))).Value;
    }

    /// <summary>The reflected field or property.</summary>
    public MemberInfo Member { get; }
    /// <summary>Display label.</summary>
    public string Label { get; }
    /// <summary>Declared value type.</summary>
    public Type ValueType { get; }
    /// <summary>Ordered attributes, including attributes not yet handled by the core inspector.</summary>
    public IReadOnlyList<Attribute> Attributes => _attributes;
    /// <summary>Visibility attributes.</summary>
    public IReadOnlyList<Attribute> Visibility { get; private set; } = [];
    /// <summary>Layout and ordering attributes.</summary>
    public IReadOnlyList<Attribute> Layout { get; private set; } = [];
    /// <summary>Editing constraints.</summary>
    public IReadOnlyList<Attribute> Validation { get; private set; } = [];
    /// <summary>Hints selecting a presentation or control.</summary>
    public IReadOnlyList<Attribute> RenderingHints { get; private set; } = [];
    /// <summary>Lower values appear earlier; ties preserve the original member order.</summary>
    public int Priority { get; }
    /// <summary>Whether the member should be included in the form.</summary>
    public bool IsVisible { get; }
    /// <summary>Whether editing is disabled.</summary>
    public bool IsReadOnly { get; }
    /// <summary>Whether the member belongs to the type rather than to an instance; shown only with <c>[Show]</c>.</summary>
    public bool IsStatic { get; }

    /// <summary>Reads a live value using the getter compiled when metadata was created.</summary>
    public object? GetValue(object target) => _read.Value(target);

    /// <summary>Finds the first attribute of a given type without reflecting again.</summary>
    public TAttribute? GetAttribute<TAttribute>() where TAttribute : Attribute =>
        _attributes.OfType<TAttribute>().FirstOrDefault();

    /// <summary>Finds all attributes of a given type without reflecting again.</summary>
    public IReadOnlyList<TAttribute> GetAttributes<TAttribute>() where TAttribute : Attribute =>
        [.. _attributes.OfType<TAttribute>()];

    IReadOnlyList<Attribute> Select(Func<Attribute, bool> predicate) =>
        Array.AsReadOnly([.. _attributes.Where(predicate)]);

    static bool IsVisibilityAttribute(Attribute attribute) =>
        attribute is ShowAttribute or HideAttribute or ShowIfAttribute or HideIfAttribute;

    static bool IsLayoutAttribute(Attribute attribute) => attribute is SetOrderAttribute or ExpandAttribute;

    static bool IsValidationAttribute(Attribute attribute) =>
        attribute is ReadOnlyAttribute or RangeAttribute or MinValueAttribute or MaxValueAttribute
            or EnableIfAttribute or DisableIfAttribute or ValidateInputAttribute;

    static bool IsRenderingHintAttribute(Attribute attribute) =>
        attribute is NumericUpDownAttribute or TooltipAttribute or LabelTextAttribute
            or ProgressBarAttribute or InfoBoxAttribute or PropertySpaceAttribute;

    /// <summary>
    /// Constants never show; <c>[Show]</c> otherwise always does, and members shown by default do
    /// unless hidden.
    /// </summary>
    bool IsShown(MemberInfo member) =>
        member is not FieldInfo { IsLiteral: true }
        && ((IsShownByDefault(member) && !IsStatic && GetAttribute<HideAttribute>() is null)
            || GetAttribute<ShowAttribute>() is not null);

    static Type ValueTypeOf(MemberInfo member) => member switch
    {
        PropertyInfo property => property.PropertyType,
        FieldInfo field => field.FieldType,
        _ => throw new ArgumentException("Expected a field or property", nameof(member))
    };

    /// <summary>
    /// A public field, read-only ones included since reading a field is cheap, or a property with a public
    /// getter and any setter. A get-only property is computed, so it is shown only on request.
    /// </summary>
    static bool IsShownByDefault(MemberInfo member) => member switch
    {
        PropertyInfo property => (property.GetMethod?.IsPublic ?? false) && property is { CanRead: true, CanWrite: true },
        FieldInfo field => field.IsPublic,
        _ => false
    };

    /// <summary>Whether the language lets the member be assigned after construction.</summary>
    static bool IsAssignable(MemberInfo member) => member switch
    {
        PropertyInfo property => property.CanWrite,
        FieldInfo field => !field.IsInitOnly && !field.IsLiteral,
        _ => false
    };

    static Func<object, object?> CompileGetter(MemberInfo member)
    {
        var target = Expression.Parameter(typeof(object), "target");
        var instance = Expression.Convert(target, member.DeclaringType!);
        Expression access = member switch
        {
            PropertyInfo property => Expression.Property(property.GetMethod!.IsStatic ? null : instance, property),
            FieldInfo field => Expression.Field(field.IsStatic ? null : instance, field),
            _ => throw new ArgumentException("Expected a field or property", nameof(member))
        };
        return Expression.Lambda<Func<object, object?>>(
            Expression.Convert(access, typeof(object)), target).Compile();
    }
}
