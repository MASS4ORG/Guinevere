# Autoformers

A GUI-free form model. `FormBuilder.Build(target, options)` reflects a plain C# object into a `FormModel`: sections of `FormField`s, `CollectionField` views over lists, arrays and dictionaries, and `[Button]` actions. Member visibility, order, read-only state, ranges and tooltips come from `MASS4.Attributes`.

Each `FormSection` exposes an ordered `Layout` tree. Its leaf items refer to the existing fields, and its group items describe box and foldout nesting without depending on a GUI package. Group identity anchors to the first field in the section.

![Guinevere Excalibur controls](../docs/guinevere-autoformers-examples.webp)

The model never saves, validates or logs on its own. `FormOptions` supplies the consumer's policy:

- `MutationNotifier`: called with the mutated object after each write, for dirty tracking, undo or autosave.
- `ReadOnly`: disables writes, resizing and actions throughout the form, including collection entries.
- `AcceptsNull`: which member types may be set to null (default: `Nullable<T>` only).
- `FailureReporter`: receives exceptions from getters, setters and actions; the form otherwise discards them.

Consumers add their own structure on top, for example a heading switch through `FormSection.EnabledField`, or calculated rows with `FormField.Display`.

Use `[ValueDropdown(nameof(Options))]` when a field's choices come from its owner. The provider must return `IEnumerable<ValueOption<T>>` where `T` matches the field type. `ValueOption<T>` pairs a display label with the typed value to write. The accessor delegate is cached by owner type, while provider results refresh each frame. For combined fields, only values supported by every owner appear; mixed or unsupported current values have no selected option until the user chooses one. Provider failures are reported through `FormOptions` and produce no choices for that field. Hosts can expose asset, scene or other project-specific choices without adding those concepts to this library. When composing forms in code, `field.ValueDropdown<Owner, Value>(owner => ...)` supplies the same typed choices without reflection. Typed rules can use `rules.For(model => model.Member).ValueDropdown(owner => owner.Options)`.

`[TypeFilter(typeof(T))]` limits which runtime value types can use an inline form. `[InlineEditor(false)]` keeps a reference as a regular field instead. `FormRenderContext.CanInline` remains the host-wide policy for nested forms.

Apply `[ShowIf(nameof(Member))]`, `[HideIf(nameof(Member))]`, `[EnableIf(nameof(Member))]` or `[DisableIf(nameof(Member))]` to a field or property. The name must resolve on the same object to a bool field, bool property or parameterless bool method. Invalid names report a condition failure and hide or disable the affected member. You can also call `field.ShowIf<T>(owner => ...)`, `HideIf<T>(...)` or `EnableIf<T>(...)` while composing a model. Combined fields pass visibility and editing rules only when all owners pass; condition results are held constant across both GUI passes.

`[ValidateInput]` and typed `FormRuleBuilder<T>` validators provide informational validation by default. `FormField.Validate()` returns headless results with owner, member, validator name, severity and message; `ValidationMessages()` remains the renderer-facing message view. Typed rules can select a field with `rules.For(model => model.Member)`, then add `ShowIf`, `HideIf`, `EnableIf` and `Validate` delegates. `FormOptions.ValidationPolicy` selects informational (default), reject-invalid, or stage-until-commit behavior. Rejected candidates are checked against every validator before any selected object is written. Staged fields apply pending values only through `FormField.Commit()`. `[MinValue]` and `[MaxValue]` clamp numeric edits, including combined fields, and fail closed when a bound cannot represent a valid value.

Dependency direction: `MASS4.Attributes` → `Autoformers` → renderers → applications. This library references no GUI toolkit.

Enum presentation metadata (`[EnumButtons]`, `[EnumPaging]` and member `[EnumLabel]`) is consumed by [Autoformers.Excalibur](../Autoformers.Excalibur/README.md#enum-fields). See [MASS4.Attributes](../Attributes/README.md) for the attribute catalog.
