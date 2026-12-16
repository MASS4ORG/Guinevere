using Microsoft.CodeAnalysis;

namespace MASS4.Autoformers.Analyzer;

/// <summary>The diagnostics this analyzer reports; every one is a warning unless the consumer raises it.</summary>
public static class Descriptors
{
    const string Category = "Autoformers";

    /// <summary>A referenced member does not exist where the runtime looks for it.</summary>
    public static readonly DiagnosticDescriptor MemberNotFound = Create("AF0001", "Referenced member was not found",
        "Member '{0}' referenced by {1} was not found on '{2}'",
        "The runtime resolves the name on the declaring type and its base types and reports a failure at form build "
        + "time when nothing matches. ShowIf, HideIf, EnableIf and DisableIf names are used as written, so a '$' "
        + "prefix is not accepted there.");

    /// <summary>A ShowIf, HideIf, EnableIf, DisableIf, group VisibleIf or InfoBox visibility member is wrong.</summary>
    public static readonly DiagnosticDescriptor Condition = Create("AF0002", "Condition member has the wrong shape",
        "Member '{0}' referenced by {1} on '{2}' {3}",
        "A condition must name one field, property with a getter, or parameterless value-returning method. Without "
        + "a comparison value it must be a bool, nullable or reference member; with one, the value must be "
        + "assignable to the member type. Group and InfoBox VisibleIf members must return bool.");

    /// <summary>An OnValueChanged or OnCollectionChanged callback has an unsupported signature.</summary>
    public static readonly DiagnosticDescriptor Callback = Create("AF0003", "Callback has the wrong signature",
        "Method '{0}' referenced by {1} on '{2}' {3}",
        "OnValueChanged takes a void method with no parameters or two parameters assignable from the field value "
        + "type. OnCollectionChanged takes a void method with no parameters, a CollectionChange, or a "
        + "CollectionChange and the collection. Exactly one overload may match.");

    /// <summary>A ValidateInput member has an unsupported shape.</summary>
    public static readonly DiagnosticDescriptor Validator = Create("AF0004", "Validator has the wrong shape",
        "Member '{0}' referenced by {1} on '{2}' {3}",
        "A validator must be an instance bool field, bool property, parameterless bool method, or bool method taking "
        + "the field value, optionally followed by 'ref string message' and 'ref InfoBoxType? messageType'.");

    /// <summary>A ValueDropdown provider does not return an enumerable of the field's values or options.</summary>
    public static readonly DiagnosticDescriptor Dropdown = Create("AF0005", "Dropdown provider has the wrong type",
        "Member '{0}' referenced by {1} on '{2}' {3}",
        "A provider is one field, property or parameterless method returning IEnumerable of the value type, "
        + "IEnumerable of ValueOption of the value type, or a non-generic IEnumerable. A leading '$' is ignored.");

    /// <summary>A TypeFilter provider does not return an enumerable of types.</summary>
    public static readonly DiagnosticDescriptor TypeFilter = Create("AF0006", "Type filter provider has the wrong type",
        "Member '{0}' referenced by {1} on '{2}' {3}",
        "A provider is one instance field, property or parameterless method returning IEnumerable of Type. A "
        + "leading '$' is ignored.");

    /// <summary>A ListDrawerSettings custom add or remove function has an unsupported signature.</summary>
    public static readonly DiagnosticDescriptor ListFunction = Create("AF0007", "List function has the wrong signature",
        "Method '{0}' referenced by {1} on '{2}' {3}",
        "CustomAddFunction is one parameterless method returning void or the element type. CustomRemoveIndexFunction "
        + "is one void method taking an int; CustomRemoveElementFunction is one void method taking the element type.");

    /// <summary>A MinValue, MaxValue or Range getter member does not return a number.</summary>
    public static readonly DiagnosticDescriptor Bound = Create("AF0008", "Bound getter has the wrong shape",
        "Member '{0}' referenced by {1} on '{2}' {3}",
        "A bound getter is one field, property with a getter, or parameterless value-returning method whose value "
        + "converts to a number. A leading '$' is ignored.");

    /// <summary>Every descriptor, in id order.</summary>
    public static readonly System.Collections.Immutable.ImmutableArray<DiagnosticDescriptor> All =
        System.Collections.Immutable.ImmutableArray.Create(MemberNotFound, Condition, Callback, Validator, Dropdown,
            TypeFilter, ListFunction, Bound);

    static DiagnosticDescriptor Create(string id, string title, string message, string description) =>
        new(id, title, message, Category, DiagnosticSeverity.Warning, true, description);
}
