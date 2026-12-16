# MASS4.Autoformers.Analyzer

Optional Roslyn analyzer that checks the member names given to `MASS4.Attributes` (`[ShowIf("Name")]`,
`[OnValueChanged("Name")]`, ...) against the shapes the Autoformers runtime resolvers accept, so a typo or a wrong
signature fails at compile time instead of being reported when the form is built.

It is a separate analyzer-only package. No runtime package references it, it adds no runtime dependency, and
`DevelopmentDependency` keeps it out of your own package's dependencies. It targets `netstandard2.0` and loads into
any current compiler. Nothing changes until you add it:

```xml
<PackageReference Include="MASS4.Autoformers.Analyzer" Version="..." PrivateAssets="all"/>
```

## Diagnostics

Every diagnostic is a **warning** by default in category `Autoformers`; none is an error unless you raise it.

| Id | Checks |
|----|--------|
| AF0001 | A referenced member does not exist on the declaring type or its bases. |
| AF0002 | `ShowIf`/`HideIf`/`EnableIf`/`DisableIf` member is not a field, getter property or parameterless value method, is ambiguous, is a non-bool value type without a comparison value, or cannot be compared with the given value. Group `VisibleIf` and `InfoBox` visibility members must return `bool`. |
| AF0003 | `OnValueChanged` is not exactly one void method with no parameters or two parameters assignable from the field value; `OnCollectionChanged` is not exactly one void method taking nothing, a `CollectionChange`, or a `CollectionChange` and the collection. |
| AF0004 | `ValidateInput` is not an instance bool field, property, method, or method taking the value with optional `ref string` and `ref InfoBoxType?`. |
| AF0005 | `ValueDropdown` provider does not return `IEnumerable<T>`, `IEnumerable<ValueOption<T>>` or a non-generic `IEnumerable`, or is ambiguous. |
| AF0006 | `TypeFilter` provider is not one instance field, property or parameterless method returning `IEnumerable<Type>`. |
| AF0007 | `ListDrawerSettings` `CustomAddFunction` / `CustomRemoveIndexFunction` / `CustomRemoveElementFunction` has the wrong parameters or return type. |
| AF0008 | `MinValue`/`MaxValue`/`Range` getter member does not return a value convertible to a number. |

The rules mirror the runtime resolvers: a leading `$` is removed for presentation, dropdown, type filter and bound
references but not for conditions, callbacks and validators; inherited members, `static` versus instance, overloads
(exactly one may match) and accessibility follow the same lookup the resolver uses. `@expression` strings are not
parsed, and a name is checked only against the declaring type, so members added by a more derived runtime type are
not seen.

## Adopting and raising severity

Warnings do not break a build. To adopt gradually, leave the defaults, fix what is reported, then raise the rules you
want enforced in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.AF0001.severity = error
dotnet_diagnostic.AF0002.severity = error
# silence one rule
dotnet_diagnostic.AF0008.severity = none
# or raise every Autoformers rule
dotnet_analyzer_diagnostic.category-Autoformers.severity = error
```

## Cost

The package adds one small analyzer DLL to compilation (it runs once per annotated field, property and method) and
requires the compiler to load `Microsoft.CodeAnalysis.CSharp` 4.8 or newer, which every supported SDK ships.
