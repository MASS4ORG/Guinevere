# Autoformers

A GUI-free form model. `FormBuilder.Build(target, options)` reflects a plain C# object into a `FormModel`: sections of `FormField`s, `CollectionField` views over lists, arrays and dictionaries, and `[Button]` actions. Member visibility, order, read-only state, ranges and tooltips come from `MASS4.Attributes`.

![Guinevere Excalibur controls](../docs/guinevere-autoformers-examples.webp)

The model never saves, validates or logs on its own. `FormOptions` supplies the consumer's policy:

- `MutationNotifier`: called with the mutated object after each write, for dirty tracking, undo or autosave.
- `ReadOnly`: disables writes, resizing and actions throughout the form, including collection entries.
- `AcceptsNull`: which member types may be set to null (default: `Nullable<T>` only).
- `FailureReporter`: receives exceptions from getters, setters and actions; the form otherwise discards them.

Consumers add their own structure on top, for example a heading switch through `FormSection.EnabledField`, or calculated rows with `FormField.Display`.

Apply `[ShowIf(nameof(Member))]`, `[HideIf(nameof(Member))]`, `[EnableIf(nameof(Member))]` or `[DisableIf(nameof(Member))]` to a field or property. The name must resolve on the same object to a bool field, bool property or parameterless bool method. Invalid names report a condition failure and hide or disable the affected member. You can also call `field.ShowIf<T>(owner => ...)`, `HideIf<T>(...)` or `EnableIf<T>(...)` while composing a model. Combined fields pass visibility and editing rules only when all owners pass; condition results are held constant across both GUI passes.

Dependency direction: `MASS4.Attributes` → `Autoformers` → renderers → applications. This library references no GUI toolkit.

Enum presentation metadata (`[EnumButtons]`, `[EnumPaging]` and member `[EnumLabel]`) is consumed by [Autoformers.Excalibur](../Autoformers.Excalibur/README.md#enum-fields). See [MASS4.Attributes](../Attributes/README.md) for the attribute catalog.
