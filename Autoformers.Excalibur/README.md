# Autoformers.Excalibur

Draws a `Autoformers` model with Excalibur controls.

```csharp
var context = new FormRenderContext();                 // keep one per panel: fold state lives here
gui.Form(FormBuilder.Build(settings), "settings", context);
```

- `gui.FormField(field, id, context)` draws one labelled row; `gui.FormFieldEditor(...)` only its editor.
- `FormDrawers` is a registry scope. `Add(...)` returns an `IDisposable` that removes exactly that registration;
  a child scope falls back to its parent and `FormDrawers.Default` holds the built-ins.
- Dispatch: attribute decorators wrap → writable type drawer → predicate drawers → collection → nested object →
  built-in (bool, string, enum, numbers) → read-only summary.
- Colors come from the `form` stylesheet rule and its theme tokens; sizes from inherited control style tokens
  (`CompactHeight`, `CompactFontSize`) plus `FormLabelWidth`, `FormIndent`, `FormCaretOpen` and `FormCaretClosed`.
- Drawing is single-threaded (the GUI thread); registration may happen from any thread.
- `[ProgressBar(min, max)]` adds a scaled progress track under a numeric editor. Mixed selections show an indeterminate track; its fixed height keeps layout identical in both GUI passes.
- `[InfoBox(message, type)]` adds an info, warning or error callout above its field. `FormRenderContext.Translate` translates the message.
- `[ValidateInput(nameof(IsValid), "Message")]` displays localized feedback while the named bool field/property, parameterless method or one-parameter method receiving the current field value returns false. Validation is evaluated per selected object and snapshotted during pass one; invalid values remain editable. Missing/ambiguous members, incompatible signatures and thrown validators show a visible diagnostic and are reported as `FormFailureKind.Validation` through `FormOptions.FailureReporter`.
- `[OnValueChanged(nameof(OnChanged))]` calls an instance method after a successful field write. The method can take no parameters or two parameters for the old and new values. Each changed owner in a multi-object edit gets one callback. Projected editors route through their owner field, and nested struct edits call the parent callback after writeback. Missing or throwing callbacks are reported as `FormFailureKind.Callback`; a callback failure does not undo the field write.
- `[OnCollectionChanged(nameof(OnChanged))]` calls an instance method after a successful form-driven collection add, remove, reorder or item edit. The callback can take no parameters or one `CollectionChange`, which identifies the operation and carries old/new values, indices and a dictionary key when relevant. Shared forms invoke it once for each owner whose mutation succeeds. Failed and read-only mutations do not invoke it; callback failures are reported as `FormFailureKind.Callback` and do not undo the mutation.
- `[ValueDropdown(nameof(Options))]` resolves a parameterless owner method or property returning `IEnumerable<ValueOption<T>>`, with `T` matching the field type. Labels and values stay typed; choices refresh during pass one and are reused in pass two. Missing current values and mixed selections show a placeholder until the user picks an option. The selection writes through the field once per changed owner, so callbacks and mutation notifications retain normal form behavior. A host can supply asset or scene choices through the provider without coupling the form library to those systems. Code-built fields can use `field.ValueDropdown<Owner, Value>(owner => ...)`.
- `[TypeFilter(typeof(T))]` limits the runtime types a nested field may expand; `[InlineEditor(false)]` prevents inline expansion for one member. Hosts can combine these with `FormRenderContext.CanInline`.
- `[MinValue(minimum)]` applies an inclusive lower bound to numeric writes as well as numeric editors and label scrubbing. A fractional minimum on an integral field rounds up to the next integer. If the effective minimum and `[Range]` maximum leave no representable value, or the minimum exceeds the field type, the field becomes read-only and reports `FormFailureKind.Validation`; nonnumeric fields are rejected the same way. Null remains governed by `FormOptions.AcceptsNull`.
- `[PropertySpace(before, after)]` adds explicit pixel spacing around a field. Both arguments default to zero and must be finite and nonnegative.
- `[Indent(amount)]` indents a row, and `[Decorator(text)]` displays localized helper text above it.
- `[Delayed]` keeps string and numeric edits in their editor until Enter submits them; `[TextArea]` submits with Ctrl+Enter. The model and mutation callbacks update only on submission.
- `[MinMaxSlider(min, max)]` edits both endpoints of an `NumericRange<T>` property with ordered sliders. Each endpoint edit writes one complete range through the field mutation path, so combined selections update all owners and read-only policy stays in effect. Bounds intersect the attribute limits, `[Range]`, `[MinValue]`, `[MaxValue]` and the numeric type limits; slider movement uses `float` precision.
- `[SuffixLabel("unit")]` adds a short unit or qualifier after supported value editors. Style it with the `form-suffix` PSS selector.
- `[Button]` also accepts method parameters: their declared types render as inline form fields and their current values are passed to the method once per click. Use `[Button("Bake", Icon = "✓", Size = ButtonSize.Small)]` for an explicit label, glyph and size; `form-button`, `form-button.small` and `form-button.large` are styled by PSS. Parameterless methods keep the same button behavior. Ref and `out` parameters are skipped.
- `[FoldoutGroup("Name", expanded: false)]` collects matching fields in a collapsible bordered panel; foldouts start expanded by default. `[BoxGroup("Name")]` collects fields in a titled bordered panel. Apply multiple group attributes to nest groups in attribute order. Prefix a name with `$` to read the current title from an owner property or field, such as `[BoxGroup("$GroupTitle")]`. Names group fields across the section, including non-adjacent fields. Group identity is anchored to the first member in section order, so visibility changes do not move its fold state. Multi-object dynamic titles show an em dash when the selected objects have different titles. Style group headings and their values area with the `form-group-title` and `form-group-values` PSS selectors.
- `[TabGroup("Set/Tab")]`, `[HorizontalGroup("Name")]`, `[VerticalGroup("Name")]`, `[ColumnGroup("Name")]`, `[TitleGroup("Name")]`, `[ToggleGroup("BooleanMember")]` and `[ButtonGroup("Name")]` add ordered group metadata to `FormSection.Layout`. Horizontal groups draw fields side by side; column groups draw ordered vertical columns side by side. `[ButtonGroup]` on a `[Button]` method places its action and arguments in the ordered action tree. Action argument edits persist when a section is rebuilt for the same target and method. Tab groups retain one selected tab per set in `FormRenderContext`; toggle groups read and write the named boolean field or property and show their members while it is true. Keep one context per panel to retain tab selection. Invalid toggle controller members are reported through the owning field's failure policy and leave the group closed.
- `[FilePath("png", ".jpg")]` filters the file picker listing and rejects a selected file with another extension. The path text remains freely editable; `[FilePath]` accepts any extension. `[FolderPath]` opens a directory picker.

Depends on `MASS4.Guinevere`, `MASS4.Guinevere.Excalibur` and `Autoformers` only; never on Gaya or Turian.

## Enum fields

```csharp
using MASS4.Attributes;

[Flags]
public enum Permissions { None = 0, Read = 1, Write = 2 }
public enum Mode { Preview, Edit, Play }

public sealed class Settings
{
    public Permissions Access { get; set; }       // Searchable flag dropdown.
    [EnumButtons] public Mode Mode { get; set; } // One horizontal button group.
    [EnumPaging] public Mode Step { get; set; }  // Dropdown plus previous/next.
}
```

No enum attribute is needed for the searchable dropdown. `[Flags]` enables independent checkbox/button selection, and mixed flag edits preserve each owner's unrelated bits. Selecting None clears the full mask; paging replaces the full value and wraps through declared choices. `[EnumButtons]` takes precedence when both presentation attributes are present. Use button groups for short option lists; they currently occupy one row.

Apply `[EnumLabel("Display label")]` to an enum member to override its name. `FormRenderContext.Translate` translates these labels. Read-only enum fields use the read-only summary. See the [attribute catalog](../Attributes/README.md) for custom selection controls.
