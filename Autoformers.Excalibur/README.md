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
- `[OnValueChanged(nameof(OnChanged))]` calls a parameterless instance method after a successful field write. Each changed owner in a multi-object edit gets one callback. Projected editors route through their owner field, and nested struct edits call the parent callback after writeback. Missing or throwing callbacks are reported as `FormFailureKind.Callback`; a callback failure does not undo the field write.
- `[MinValue(minimum)]` applies an inclusive lower bound to numeric writes as well as numeric editors and label scrubbing. A fractional minimum on an integral field rounds up to the next integer. If the effective minimum and `[Range]` maximum leave no representable value, or the minimum exceeds the field type, the field becomes read-only and reports `FormFailureKind.Validation`; nonnumeric fields are rejected the same way. Null remains governed by `FormOptions.AcceptsNull`.
- `[PropertySpace(before, after)]` adds explicit pixel spacing around a field. Both arguments default to zero and must be finite and nonnegative.
- `[SuffixLabel("unit")]` adds a short unit or qualifier after supported value editors. Style it with the `form-suffix` PSS selector.
- `[FoldoutGroup("Name", expanded: false)]` collects matching fields in a collapsible bordered panel; foldouts start expanded by default. `[BoxGroup("Name")]` collects fields in a titled bordered panel. Prefix the name with `$` to read the current title from an owner property or field, such as `[BoxGroup("$GroupTitle")]`. Names group fields across the section, including non-adjacent and nested fields. Foldout takes precedence if one field has both attributes. Group identity is anchored to the first member in section order, so visibility changes do not move its fold state. Multi-object dynamic titles show an em dash when the selected objects have different titles. Style group headings and their values area with the `form-group-title` and `form-group-values` PSS selectors.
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
