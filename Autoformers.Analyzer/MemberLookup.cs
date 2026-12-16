using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MASS4.Autoformers.Analyzer;

/// <summary>Finds members the way the runtime resolvers do and answers their type questions.</summary>
static class MemberLookup
{
    /// <summary>Every member named so on the type and each base type, of any accessibility and staticness.</summary>
    public static List<ISymbol> Chain(INamedTypeSymbol owner, string name)
    {
        var found = new List<ISymbol>();
        for (var type = owner; type is not null; type = type.BaseType)
        {
            found.AddRange(type.GetMembers(name).Where(IsMember));
        }

        return found;
    }

    /// <summary>
    /// Members reflection returns without flattening: all of the type's own, then the non-private instance members of
    /// its bases that no override replaced.
    /// </summary>
    public static List<ISymbol> Reflected(INamedTypeSymbol owner, string name)
    {
        var found = new List<ISymbol>();
        var overridden = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        for (var type = owner; type is not null; type = type.BaseType)
        {
            foreach (var member in type.GetMembers(name).Where(IsMember))
            {
                var inherited = !SymbolEqualityComparer.Default.Equals(type, owner);
                if (overridden.Contains(member) || inherited && (member.IsStatic
                        || member.DeclaredAccessibility == Accessibility.Private))
                {
                    continue;
                }

                found.Add(member);
                var next = (member as IMethodSymbol)?.OverriddenMethod
                    ?? (ISymbol?)(member as IPropertySymbol)?.OverriddenProperty;
                if (next is not null)
                {
                    overridden.Add(next);
                }
            }
        }

        return found;
    }

    /// <summary>Collapses an override and the member it overrides into one, like reflection does.</summary>
    public static List<IMethodSymbol> DistinctMethods(IEnumerable<ISymbol> members)
    {
        var roots = new List<IMethodSymbol>();
        foreach (var method in members.OfType<IMethodSymbol>())
        {
            var root = method;
            while (root.OverriddenMethod is { } next)
            {
                root = next;
            }

            if (!roots.Any(existing => SymbolEqualityComparer.Default.Equals(existing, root)))
            {
                roots.Add(root);
            }
        }

        return roots;
    }

    /// <summary>The runtime's readable members: fields, getter properties without an indexer, value methods.</summary>
    public static bool IsReadable(ISymbol member) => member switch
    {
        IFieldSymbol => true,
        IPropertySymbol property => property.GetMethod is not null && property.Parameters.Length == 0,
        IMethodSymbol method => method is
        { MethodKind: MethodKind.Ordinary, IsGenericMethod: false, ReturnsVoid: false }
            && method.Parameters.Length == 0,
        _ => false,
    };

    /// <summary>The type a field, property or method yields when read.</summary>
    public static ITypeSymbol? ValueType(ISymbol member) => member switch
    {
        IFieldSymbol field => field.Type,
        IPropertySymbol property => property.Type,
        IMethodSymbol method => method.ReturnType,
        _ => null,
    };

    /// <summary>Whether a value of <paramref name="from"/> can be stored where <paramref name="to"/> is expected, as
    /// <c>Type.IsAssignableFrom</c> answers.</summary>
    public static bool Assignable(Compilation compilation, ITypeSymbol from, ITypeSymbol to)
    {
        if (from.TypeKind == TypeKind.Error || to.TypeKind == TypeKind.Error)
        {
            return true;
        }

        var conversion = ((CSharpCompilation)compilation).ClassifyConversion(from, to);
        return conversion.IsIdentity
            || conversion is { IsImplicit: true, IsReference: true }
            || conversion.IsBoxing
            || to is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
            && SymbolEqualityComparer.Default.Equals(nullable.TypeArguments[0], from);
    }

    /// <summary>The element type of a list, array or <c>IList&lt;T&gt;</c>, or null for any other type.</summary>
    public static ITypeSymbol? ListElement(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            return null;
        }

        var list = type.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IList_T
            ? type as INamedTypeSymbol
            : type.AllInterfaces.FirstOrDefault(static i =>
                i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IList_T);
        return list?.TypeArguments[0];
    }

    /// <summary>Removes a leading <c>$</c> the way presentation, dropdown and type filter references do.</summary>
    public static string Strip(string name) => name.StartsWith("$") ? name.Substring(1) : name;

    static bool IsMember(ISymbol member) => member is IFieldSymbol or IPropertySymbol or IEventSymbol
        or INamedTypeSymbol
        || member is IMethodSymbol { MethodKind: MethodKind.Ordinary };
}
