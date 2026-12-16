# MASS4.Attributes

Shared metadata for forms, editor tools, stable type identity and service discovery. Consumers implement the behavior; this library references neither Turian, Gaya nor a GUI toolkit.

`Autoformers` builds editable forms from these attributes. Engine-specific component, asset and serialization rules live in Turian.Engine.Attributes.

## Form attributes

Use `using MASS4.Attributes;`. Presentation is implemented by [Autoformers.Excalibur](../Autoformers.Excalibur/README.md); the attributes themselves contain only metadata.

| Attribute | Purpose |
|---|---|
| `[Show]`, `[Hide]` | Include a nonpublic field/property or exclude a member from the form. |
| `[ShowIf(nameof(Member))]`, `[HideIf(nameof(Member))]` | Show or hide a field, property or button when a named bool or reference field, property or parameterless method is true or non-null. Supply a second argument to compare with a specific value. |
| `[EnableIf(nameof(Member))]`, `[DisableIf(nameof(Member))]` | Allow or disable edits and button actions using the same condition and optional value comparison. |
| `[SetOrder(priority)]` | Order members; lower priorities appear first. |
| `[ReadOnly]` | Display a member without allowing edits. |
| `[Range(min, max)]` | Constrain the numeric editor. |
| `[MinValue(minimum)]` | Clamp writes to an inclusive minimum for numeric fields; integer fields round fractional minima up. If the effective minimum and `[Range]` leave no representable value, or the minimum exceeds the field type, the field fails closed and reports a validation failure. |
| `[MaxValue(maximum)]` | Clamp numeric writes to an inclusive maximum. Integer fields round fractional maxima down. `MinValue` and `MaxValue` also apply to each component of `Vector2`, `Vector3` and `Vector4`. |
| `[Required]`, `[Required("Message")]` | Display a missing-value message without blocking writes. |
| `[ValidateInput(nameof(IsValid), "Message")]` | Display localized feedback while a named bool field/property, parameterless method or one-parameter method receiving the current value returns false. Validation is informational by default; form options can reject invalid values. Lookup, signature and invocation failures go to the form failure reporter. |
| `[OnValueChanged(nameof(OnChanged))]` | Invoke an instance method after a successful value change. The callback accepts no arguments or the old and new values. |
| `[OnCollectionChanged(nameof(OnChanged))]` | Invoke an instance method after a collection edit. Pass two method names to receive callbacks before and after the edit. A callback can accept a `CollectionChange` and the collection, the change alone, or no arguments. |
| `[Title("Heading", "Subtitle")]` | Add a heading above a field. |
| `[FoldoutGroup("Name")]`, `[BoxGroup("Name")]` | Collect members with the same group name under a collapsible heading or inside a titled box; `showLabel: false` hides a box title and `centerLabel: true` centers it. Unnamed `[BoxGroup]` members share one box. Apply multiple group attributes to nest a member in ordered groups. Every group attribute takes `Order` to sort it among sibling groups and ungrouped members, lower first; unset, it stays at its first member's place. |
| `[TabGroup("Tab")]`, `[TabGroup("Set", "Tab")]` | Assign a member to a tab in the default or a named set. `[TabGroup("Set/Tab")]` also names a set and tab. The renderer keeps one selected tab per set in its render context. |
| `[HorizontalGroup("Name")]`, `[VerticalGroup("Name")]`, `[ColumnGroup("Name")]` | Place members in ordered horizontal, vertical or column layout groups. |
| `[TitleGroup("Name")]`, `[ToggleGroup("BooleanMember")]`, `[ButtonGroup("Name")]` | Place members in titled, boolean-controlled or action-styled groups. Toggle controllers must be bool fields or properties on the same object. |
| `[InfoBox("Message", InfoBoxType.Warning)]` | Show a localized info, warning or error callout above a field. |
| `[PropertySpace(before, after)]` | Adjust vertical space before or after a field in pixels. Negative values reduce the surrounding space. |
| `[Indent(amount)]` | Indent a field row by the supplied pixel amount. |
| `[Decorator("Text")]` | Show localized helper text above a field. |
| `[Delayed]` | Mark a text editor for commit-on-confirm behavior. |
| `[MinMaxSlider(min, max)]` | Present a bounded `NumericRange<T>` or `Vector2` interval with slider controls. Optional fields edit each endpoint. |
| `[Tooltip("Help")]` | Add hover help. |
| `[LabelText("Label")]` | Override a field or property's display label. |
| `[SuffixLabel("unit")]` | Show a short unit or qualifier after a value. |
| `[ProgressBar(min, max)]` | Show a numeric value as a bar scaled between the supplied bounds. |
| `[HideLabel]` | Give the editor the full row width. |
| `[GuiColor("#RRGGBB")]` | Tint controls and nested content. Named colors, RGB/RGBA values, float channels and named color members are also supported. |
| `[Button]`, `[ButtonGroup("Name")]` | Expose a public or nonpublic method as a form action and optionally place it in an action group. `[ButtonGroup]` also exposes the method and uses the default group. |
| `[InlineButton(nameof(Action), "Label")]` | Place an action beside a field, with an optional icon. Parameterless instance methods can be public or nonpublic. |
| `[TextArea(minLines, maxLines)]` | Edit text in a growing multiline box, then scroll. |
| `[ListDrawerSettings(...)]` | Configure collection paging, foldout, dragging, read-only state, add/remove controls, a custom add function, item counts and element labels. |
| `[EnumLabel("Label")]` | Override an enum member's display name. |
| `[EnumButtons]` | Display an enum field/property as one horizontal button group; flags toggle independently. |
| `[EnumPaging]` | Add previous/next controls to the searchable enum dropdown. |
| `[ValueDropdown(nameof(Options))]` | Populate a typed value dropdown from a field, property or parameterless method returning `IEnumerable<T>`, `IEnumerable<ValueOption<T>>` or non-generic `IEnumerable`. The provider runs at each frame build and its compiled accessor is cached by owner type. On a list, choose dropdowns for elements or for insertion; `IsUniqueList` and `ExcludeExistingValuesInList` set the duplicate policy. |
| `[TypeFilter(typeof(T))]`, `[TypeFilter(nameof(Types))]` | Offer constructible runtime types from a fixed list or a named provider. The host can restrict inline rendering. |
| `[InlineEditor(false)]` | Keep a reference field out of the nested inline form renderer. |
| `[FilePath(".png", ".jpg")]` | Add a file picker filtered to the listed simple extensions; the path text remains editable. Configure parent folder, relative or absolute storage, slash style and optional existence validation. |
| `[FolderPath]` | Add a folder picker beside an editable path with the same path options. |

Enum fields use searchable dropdowns by default; `[Flags]` is the standard .NET attribute that enables multiple selection. Selecting zero clears a flag value, while paging replaces its full value. `[EnumButtons]` takes precedence over `[EnumPaging]` if both are present. Labels use member names unless overridden; enum aliases share one numeric choice. Enum member visibility, icons and obsolete diagnostics are not currently implemented. See the [enum examples](../Autoformers.Excalibur/README.md#enum-fields).

## Host metadata

These attributes expose information for application consumers. Autoformers retains member metadata, but a host must implement behavior beyond the form attributes above.

| Attribute | Purpose |
|---|---|
| `[Expand(defaultExpanded)]` | Request an initial expanded state. |
| `[NumericUpDown]` | Request numeric increment/decrement controls. |
| `[CustomEditor(typeof(Editor))]`, `[DefaultEditor]` | Declare editor selection metadata. |
| `[EditorSetting("Path", ...)]` | Describe a settings page or option. |
| `[MenuItem("Path")]`, `[Panel("Name")]` | Describe commands and dock panels. |
| `[DefaultOption]` | Mark a fallback importer. |
| `[TypeId("guid")]` | Declare a stable type identity for serialization consumers. |
| `[InternalService(...)]` | Declare a service type and `InternalServiceLifetime`. |
| `[SuppressPrivate]` | Prevent an attribute from implicitly exposing nonpublic members. |
