using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace MASS4.Autoformers.Analyzer;

/// <summary>One check per runtime resolver: why the candidates do not bind, or null when they do.</summary>
static class Rules
{
    const string ReadableShape = "must name a field, property with a getter and no indexer, or parameterless "
        + "value-returning method";

    public static string? Condition(Compilation compilation, List<ISymbol> found, bool hasExpected,
        TypedConstant expected)
    {
        var readable = found.Where(MemberLookup.IsReadable).ToArray();
        if (readable.Length != 1)
        {
            return readable.Length > 1 ? "is ambiguous" : ReadableShape;
        }

        var type = MemberLookup.ValueType(readable[0])!;
        if (!hasExpected && type.IsValueType && type.SpecialType != SpecialType.System_Boolean
            && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T)
        {
            return "must name a bool or reference member, or supply a comparison value";
        }

        return hasExpected && !expected.IsNull && expected.Type is { } valueType
            && !MemberLookup.Assignable(compilation, valueType, type)
            ? $"cannot compare '{type.ToDisplayString()}' with '{valueType.ToDisplayString()}'"
            : null;
    }

    public static string? Flag(List<ISymbol> found)
    {
        var readable = found.Where(MemberLookup.IsReadable).ToArray();
        if (readable.Length != 1)
        {
            return readable.Length > 1 ? "is ambiguous" : ReadableShape;
        }

        var type = MemberLookup.ValueType(readable[0])!;
        var nullable = (type as INamedTypeSymbol)?.TypeArguments.FirstOrDefault();
        return type.SpecialType is SpecialType.System_Boolean or SpecialType.System_Object
            || type.TypeKind == TypeKind.TypeParameter
            || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && nullable?.SpecialType == SpecialType.System_Boolean
            ? null
            : "must return a bool";
    }

    public static string? Number(List<ISymbol> found)
    {
        var readable = found.Where(MemberLookup.IsReadable).ToArray();
        if (readable.Length != 1)
        {
            return readable.Length > 1 ? "is ambiguous" : ReadableShape;
        }

        var type = MemberLookup.ValueType(readable[0])!;
        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            type = ((INamedTypeSymbol)type).TypeArguments[0];
        }

        return type.TypeKind is TypeKind.Enum or TypeKind.TypeParameter or TypeKind.Interface
            || type.SpecialType is SpecialType.System_Object or SpecialType.System_String or SpecialType.System_Boolean
                or SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16
                or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32
                or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Single
                or SpecialType.System_Double or SpecialType.System_Decimal
            ? null
            : "must return a value that converts to a number";
    }

    public static string? ValueCallback(Compilation compilation, List<ISymbol> found, ITypeSymbol valueType)
    {
        var matches = MemberLookup.DistinctMethods(found).Count(method =>
            method is { IsGenericMethod: false, ReturnsVoid: true }
            && (method.Parameters.Length == 0 || method.Parameters.Length == 2 && method.Parameters.All(parameter =>
                parameter.RefKind == RefKind.None && MemberLookup.Assignable(compilation, valueType, parameter.Type))));
        return matches == 1 ? null : matches > 1 ? "is ambiguous"
            : "must name a method returning void with no parameters or two compatible value parameters";
    }

    public static string? CollectionCallback(Compilation compilation, List<ISymbol> found, ITypeSymbol collectionType)
    {
        var matches = MemberLookup.DistinctMethods(found).Count(method =>
            method is { IsGenericMethod: false, ReturnsVoid: true } && method.Parameters.Length switch
            {
                0 => true,
                1 => IsChange(method.Parameters[0]),
                2 => IsChange(method.Parameters[0]) && method.Parameters[1].RefKind == RefKind.None
                    && MemberLookup.Assignable(compilation, collectionType, method.Parameters[1].Type),
                _ => false,
            });
        return matches == 1 ? null : matches > 1 ? "is ambiguous"
            : "must accept no arguments, a CollectionChange, or a CollectionChange and the collection";
    }

    public static string? Validator(Compilation compilation, List<ISymbol> found, ITypeSymbol valueType)
    {
        var matches = found.Count(member => IsValidator(compilation, member, valueType));
        return matches == 1 ? null : matches > 1 ? "is ambiguous for this value type"
            : "must name an instance bool field, bool property, parameterless bool method, or bool method accepting "
            + "the field value, optionally with ref string message and ref InfoBoxType? messageType";
    }

    public static string? Dropdown(Compilation compilation, List<ISymbol> found, ITypeSymbol valueType)
    {
        var enumerable = compilation.GetSpecialType(SpecialType.System_Collections_Generic_IEnumerable_T);
        var option = compilation.GetTypeByMetadataName("Autoformers.ValueOption`1");
        bool Valid(ITypeSymbol type) =>
            MemberLookup.Assignable(compilation, type, enumerable.Construct(valueType))
            || option is not null && MemberLookup.Assignable(compilation, type,
                enumerable.Construct(option.Construct(valueType)))
            || MemberLookup.Assignable(compilation, type,
                compilation.GetSpecialType(SpecialType.System_Collections_IEnumerable))
            && !type.AllInterfaces.Cast<ITypeSymbol>().Append(type).Any(static i =>
                i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T);
        var count = Providers(found, Valid, true).Count();
        return count == 1 ? null : $"must identify one provider returning IEnumerable<{valueType.Name}> or "
            + $"IEnumerable<ValueOption<{valueType.Name}>>";
    }

    public static string? TypeFilter(Compilation compilation, List<ISymbol> found)
    {
        var types = (compilation.GetSpecialType(SpecialType.System_Collections_Generic_IEnumerable_T))
            .Construct(compilation.GetTypeByMetadataName("System.Type")!);
        var count = Providers([.. found.Where(static member => !member.IsStatic)],
            type => MemberLookup.Assignable(compilation, type, types), false).Count();
        return count == 1 ? null
            : "must identify one instance field, property, or parameterless method returning IEnumerable<Type>";
    }

    public static string? CustomAdd(Compilation compilation, List<ISymbol> found, ITypeSymbol element)
    {
        var count = found.OfType<IMethodSymbol>().Count(method => method is { IsGenericMethod: false }
            && method.Parameters.Length == 0
            && (method.ReturnsVoid || MemberLookup.Assignable(compilation, method.ReturnType, element)));
        return count == 1 ? null : $"must name one method with no parameters returning {element.Name} or void";
    }

    public static string? CustomRemove(Compilation compilation, List<ISymbol> found, ITypeSymbol? element)
    {
        var count = found.OfType<IMethodSymbol>().Count(method =>
            method is { IsGenericMethod: false, ReturnsVoid: true }
            && method.Parameters.Length == 1 && method.Parameters[0].RefKind == RefKind.None
            && (element is null ? method.Parameters[0].Type.SpecialType == SpecialType.System_Int32
                : MemberLookup.Assignable(compilation, element, method.Parameters[0].Type)));
        return count == 1 ? null : "must name one void method taking "
            + (element is null ? "an int index" : $"a {element.Name} element");
    }

    static IEnumerable<ISymbol> Providers(List<ISymbol> found, System.Func<ITypeSymbol, bool> valid,
        bool checkGeneric) =>
        found.Where(member => member switch
        {
            IMethodSymbol method => method.Parameters.Length == 0 && !(checkGeneric && method.IsGenericMethod)
                && !method.ReturnsVoid && valid(method.ReturnType),
            IPropertySymbol property => property.GetMethod is not null && property.Parameters.Length == 0
                && valid(property.Type),
            IFieldSymbol field => valid(field.Type),
            _ => false,
        });

    static bool IsChange(IParameterSymbol parameter) => parameter.RefKind == RefKind.None
        && parameter.Type is { Name: "CollectionChange", ContainingNamespace: { Name: "Autoformers" } space }
        && space.ContainingNamespace.IsGlobalNamespace;

    static bool IsValidator(Compilation compilation, ISymbol member, ITypeSymbol valueType) => member switch
    {
        IFieldSymbol { IsStatic: false } field => field.Type.SpecialType == SpecialType.System_Boolean,
        IPropertySymbol { IsStatic: false, GetMethod: not null, Parameters.Length: 0 } property =>
            property.Type.SpecialType == SpecialType.System_Boolean,
        IMethodSymbol { IsStatic: false, IsGenericMethod: false, MethodKind: MethodKind.Ordinary } method
            when method.ReturnType.SpecialType == SpecialType.System_Boolean => method.Parameters.Length == 0
            || method.Parameters[0].RefKind == RefKind.None
            && MemberLookup.Assignable(compilation, valueType, method.Parameters[0].Type)
            && HasTail(method.Parameters),
        _ => false,
    };

    static bool HasTail(System.Collections.Immutable.ImmutableArray<IParameterSymbol> parameters) =>
        parameters.Length switch
        {
            1 => true,
            2 => IsRef(parameters[1], SpecialType.System_String),
            3 => IsRef(parameters[1], SpecialType.System_String) && IsInfoType(parameters[2]),
            _ => false,
        };

    static bool IsRef(IParameterSymbol parameter) =>
        parameter.RefKind != RefKind.None && parameter.RefKind != RefKind.Out;

    static bool IsRef(IParameterSymbol parameter, SpecialType type) =>
        IsRef(parameter) && parameter.Type.SpecialType == type;

    static bool IsInfoType(IParameterSymbol parameter) => IsRef(parameter)
        && parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
        && nullable.TypeArguments[0] is { Name: "InfoBoxType", ContainingNamespace.Name: "Attributes" };
}
