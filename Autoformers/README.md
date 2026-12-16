# Autoformers

A GUI-free form model. `FormBuilder.Build(target, options)` reflects a plain C# object into a `FormModel`: sections of `FormField`s, `CollectionField` views over lists, arrays and dictionaries, and `[Button]` actions. Member visibility, order, read-only state, ranges and tooltips come from `MASS4.Attributes`.

Each `FormSection` exposes an ordered `Layout` tree. Its leaf items refer to the existing fields, and its group items describe box and foldout nesting without depending on a GUI package. Group identity anchors to the first field in the section.

![Guinevere Excalibur controls](../docs/guinevere-autoformers-examples.webp)

The model provides validation without a GUI; it does not save or log. `FormOptions` supplies the consumer's policy:

- `MutationNotifier`: called with the mutated object after each write, for dirty tracking, undo or autosave.
- `ReadOnly`: disables writes, resizing and actions throughout the form, including collection entries.
- `AcceptsNull`: which member types may be set to null (default: `Nullable<T>` only).
- `FailureReporter`: receives exceptions from getters, setters and actions; the form otherwise discards them.
- `PathExists`: checks file or folder existence for path annotations. When unset, validation uses the local filesystem.

Consumers add their own structure on top, for example a heading switch through `FormSection.EnabledField`, or calculated rows with `FormField.Display`.

Use `[ValueDropdown(nameof(Options))]` when a field's choices come from an owner field, property or parameterless method. The provider returns `IEnumerable<T>` or `IEnumerable<ValueOption<T>>`, where `T` matches the field type. `ValueOption<T>` pairs a display label with the typed value to write. The accessor delegate is cached by owner type, while provider results refresh each frame. For combined fields, only values supported by every owner appear; mixed or unsupported current values have no selected option until the user chooses one. Provider failures are reported through `FormOptions` and produce no choices for that field. Hosts can expose asset, scene or other project-specific choices without adding those concepts to this library. When composing forms in code, `field.ValueDropdown<Owner, Value>(owner => ...)` supplies the same typed choices without reflection. Typed rules can use `rules.For(model => model.Member).ValueDropdown(owner => owner.Options)`.

`[TypeFilter(typeof(T))]` or `[TypeFilter(nameof(Types))]` offers constructible runtime types from a fixed list or named provider. Selection uses the normal field write path. `[InlineEditor(false)]` prevents expansion without removing the selector. `FormRenderContext.CanInline` supplies a host-wide policy for nested forms and available type choices.

Apply `[ShowIf(nameof(Member))]`, `[HideIf(nameof(Member))]`, `[EnableIf(nameof(Member))]` or `[DisableIf(nameof(Member))]` to a field or property. The name resolves to a field, property or parameterless method returning a bool or reference. Supply a second argument to compare the value, for example `[ShowIf(nameof(Mode), Mode.Advanced)]`; a `[Flags]` enum member matches when it has every bit of the value. A bare `bool` second argument is Odin's `animate` flag (animation is instant), so write `(object)true` to compare with a bool. Invalid names report a condition failure and hide or disable the affected member. You can also call `field.ShowIf<T>(owner => ...)`, `HideIf<T>(...)` or `EnableIf<T>(...)` while composing a model. Combined fields pass visibility and editing rules only when all owners pass; condition results are held constant across both GUI passes.

`[ValidateInput]` validators default to `Error` severity (`MessageType`), while typed `FormRuleBuilder<T>` validators are informational unless a severity is given; `[Required]` carries its own `MessageType`, and message texts starting with `$` read a member. `FormField.Validate()` returns headless results with owner, member, validator name, severity and message; `ValidationMessages()` remains the renderer-facing message view. Typed rules can select a field with `rules.For(model => model.Member)`, then add `ShowIf`, `HideIf`, `EnableIf`, `DisableIf` and `Validate` delegates. `FormOptions.ValidationPolicy` selects informational (default), reject-invalid, or stage-until-commit behavior. Rejected candidates are checked against every validator before any selected object is written. Staged fields apply pending values only through `FormField.Commit()`. `[MinValue]` and `[MaxValue]` clamp numeric edits, including combined fields (each owner clamps to its own member-referenced bound), and fail closed when a bound cannot represent a valid value or its member cannot be read.

Dependency direction: `MASS4.Attributes` → `Autoformers` → renderers → applications. This library references no GUI toolkit.

Enum presentation metadata (`[EnumButtons]`, `[EnumPaging]` and member `[EnumLabel]`) is consumed by [Autoformers.Excalibur](../Autoformers.Excalibur/README.md#enum-fields). See [MASS4.Attributes](../Attributes/README.md) for the attribute catalog.
