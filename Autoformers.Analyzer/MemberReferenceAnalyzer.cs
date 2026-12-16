using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace MASS4.Autoformers.Analyzer;

/// <summary>Checks member names given to MASS4.Attributes against what the Autoformers resolvers accept.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MemberReferenceAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Descriptors.All;

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(Analyze, SymbolKind.Field, SymbolKind.Property, SymbolKind.Method);
    }

    static void Analyze(SymbolAnalysisContext context)
    {
        if (context.Symbol.ContainingType is not { } owner)
        {
            return;
        }

        foreach (var data in context.Symbol.GetAttributes())
        {
            if (data.AttributeClass is { ContainingNamespace: { } space } type
                && space.ToDisplayString() == "MASS4.Attributes")
            {
                new Inspection(context, owner, data).Run(type);
            }
        }
    }

    sealed class Inspection(SymbolAnalysisContext context, INamedTypeSymbol owner, AttributeData data)
    {
        readonly Compilation _compilation = context.Compilation;
        readonly ITypeSymbol? _valueType = (context.Symbol as IFieldSymbol)?.Type
            ?? (context.Symbol as IPropertySymbol)?.Type;
        readonly string _attribute = $"[{data.AttributeClass!.Name.Replace("Attribute", string.Empty)}]";

        public void Run(INamedTypeSymbol type)
        {
            if (IsDerived(type, "ConditionAttribute"))
            {
                RunCondition();
            }

            if (IsDerived(type, "PropertyGroupAttribute"))
            {
                Flag(Named("VisibleIf"), "VisibleIf");
            }

            switch (type.Name)
            {
                case "InfoBoxAttribute":
                    Flag(Ctor("visibleIfMemberName"), "visibleIfMemberName");
                    break;
                case "OnValueChangedAttribute" when _valueType is not null:
                    Callback(Ctor("methodName"), "methodName",
                        found => Rules.ValueCallback(_compilation, found, _valueType));
                    break;
                case "OnCollectionChangedAttribute" when _valueType is not null:
                    Collection(Ctor("methodName"), "methodName");
                    Collection(Ctor("before"), "before");
                    break;
                case "ValidateInputAttribute" when _valueType is not null:
                    Check(Ctor("condition"), "condition", Descriptors.Validator, false, false,
                        found => Rules.Validator(_compilation, found, _valueType));
                    break;
                case "ValueDropdownAttribute" when _valueType is not null:
                    var element = MemberLookup.ListElement(_valueType) ?? _valueType;
                    Check(Ctor("providerName"), "providerName", Descriptors.Dropdown, true, true,
                        found => Rules.Dropdown(_compilation, found, element));
                    break;
                case "TypeFilterAttribute":
                    var provider = Ctor("providerName");
                    var key = provider is null ? "FilterGetter" : "providerName";
                    Check(provider ?? Named("FilterGetter"), key, Descriptors.TypeFilter, true, true,
                        found => Rules.TypeFilter(_compilation, found));
                    break;
                case "ListDrawerSettingsAttribute" when _valueType is not null:
                    RunList(_valueType);
                    break;
                case "MinValueAttribute" or "MaxValueAttribute":
                    Number(Ctor("expression"), "expression");
                    break;
                case "RangeAttribute":
                    Number(Ctor("minGetter"), "minGetter");
                    Number(Ctor("maxGetter"), "maxGetter");
                    break;
            }
        }

        void RunCondition()
        {
            var parameters = data.AttributeConstructor?.Parameters ?? ImmutableArray<IParameterSymbol>.Empty;
            if (parameters.Length == 0 || data.ConstructorArguments[0].Value is not string name)
            {
                return;
            }

            var hasExpected = parameters.Length > 1 && parameters[1].Type.SpecialType == SpecialType.System_Object;
            var expected = hasExpected ? data.ConstructorArguments[1] : default;
            Check(name, parameters[0].Name, Descriptors.Condition, false, false,
                found => Rules.Condition(_compilation, found, hasExpected, expected));
        }

        void RunList(ITypeSymbol valueType)
        {
            if (MemberLookup.ListElement(valueType) is not { } element)
            {
                return;
            }

            Check(Named("CustomAddFunction"), "CustomAddFunction", Descriptors.ListFunction, false, true,
                found => Rules.CustomAdd(_compilation, found, element));
            if (!string.IsNullOrEmpty(Named("CustomRemoveIndexFunction")))
            {
                Check(Named("CustomRemoveIndexFunction"), "CustomRemoveIndexFunction", Descriptors.ListFunction, false,
                    true, found => Rules.CustomRemove(_compilation, found, null));
            }
            else
            {
                Check(Named("CustomRemoveElementFunction"), "CustomRemoveElementFunction", Descriptors.ListFunction,
                    false, true, found => Rules.CustomRemove(_compilation, found, element));
            }
        }

        void Flag(string? name, string key) =>
            Check(name, key, Descriptors.Condition, true, true, Rules.Flag);

        void Number(string? name, string key) =>
            Check(name, key, Descriptors.Bound, true, true, Rules.Number);

        void Callback(string? name, string key, Func<List<ISymbol>, string?> rule) =>
            Check(name, key, Descriptors.Callback, false, false, rule);

        void Collection(string? name, string key)
        {
            if (_valueType is not null)
            {
                Callback(name, key, found => Rules.CollectionCallback(_compilation, found, _valueType));
            }
        }

        void Check(string? name, string key, DiagnosticDescriptor rule, bool strip, bool reflected,
            Func<List<ISymbol>, string?> check)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            var lookup = strip ? MemberLookup.Strip(name!) : name!;
            var found = reflected ? MemberLookup.Reflected(owner, lookup) : MemberLookup.Chain(owner, lookup);
            var location = Location(key);
            if (found.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.MemberNotFound, location, name, _attribute,
                    owner.Name));
            }
            else if (check(found) is { } reason)
            {
                context.ReportDiagnostic(Diagnostic.Create(rule, location, name, _attribute, owner.Name, reason));
            }
        }

        string? Ctor(string parameter)
        {
            var parameters = data.AttributeConstructor?.Parameters ?? ImmutableArray<IParameterSymbol>.Empty;
            var index = IndexOfParameter(parameters, parameter);
            return index >= 0 && parameters[index].Type.SpecialType == SpecialType.System_String
                ? data.ConstructorArguments[index].Value as string : null;
        }

        string? Named(string property) =>
            data.NamedArguments.FirstOrDefault(pair => pair.Key == property).Value.Value as string;

        Location Location(string key)
        {
            var syntax = data.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken) as AttributeSyntax;
            var arguments = syntax?.ArgumentList?.Arguments;
            var fallback = syntax?.GetLocation() ?? context.Symbol.Locations.FirstOrDefault()
                ?? Microsoft.CodeAnalysis.Location.None;
            if (arguments is null)
            {
                return fallback;
            }

            var named = arguments.Value.FirstOrDefault(argument => argument.NameEquals?.Name.Identifier.Text == key
                || argument.NameColon?.Name.Identifier.Text == key);
            if (named is not null)
            {
                return named.Expression.GetLocation();
            }

            var parameters = data.AttributeConstructor?.Parameters ?? ImmutableArray<IParameterSymbol>.Empty;
            var position = IndexOfParameter(parameters, key);
            var positional = arguments.Value.Where(static argument => argument.NameEquals is null
                && argument.NameColon is null).ToArray();
            return position >= 0 && position < positional.Length
                ? positional[position].Expression.GetLocation() : fallback;
        }
    }

    static int IndexOfParameter(ImmutableArray<IParameterSymbol> parameters, string name)
    {
        for (var index = 0; index < parameters.Length; index++)
        {
            if (parameters[index].Name == name)
            {
                return index;
            }
        }

        return -1;
    }

    static bool IsDerived(INamedTypeSymbol type, string baseName)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.Name == baseName && current.ContainingNamespace.ToDisplayString() == "MASS4.Attributes")
            {
                return true;
            }
        }

        return false;
    }
}
