# MASS4.Attributes

Shared metadata for forms, editor tools, stable type identity and service discovery. Consumers implement the behavior; this library references neither Turian, Gaya nor a GUI toolkit.

`Autoformers` builds editable forms from these attributes. Engine-specific component, asset and serialization rules live in Turian.Engine.Attributes.

## Form attributes

Use `using MASS4.Attributes;`. Presentation is implemented by [Autoformers.Excalibur](../Autoformers.Excalibur/README.md); the attributes themselves contain only metadata.

| Attribute | Purpose |
|---|---|
| `[Show]`, `[Hide]` | Include a nonpublic field/property or exclude a member from the form. |
| `[ShowIf(nameof(Member))]`, `[HideIf(nameof(Member))]` | Show or hide a member when a bool field, property or parameterless bool method on the same object returns true. |
| `[EnableIf(nameof(Member))]`, `[DisableIf(nameof(Member))]` | Allow or disable edits when a bool field, property or parameterless bool method on the same object returns true. |
| `[SetOrder(priority)]` | Order members; lower priorities appear first. |
| `[ReadOnly]` | Display a member without allowing edits. |
| `[Range(min, max)]` | Constrain the numeric editor. |
| `[MinValue(minimum)]` | Clamp writes to an inclusive minimum for numeric fields; integer fields round fractional minima up. If the effective minimum and `[Range]` leave no representable value, or the minimum exceeds the field type, the field fails closed and reports a validation failure. |
| `[Required]`, `[Required("Message")]` | Display a missing-value message without blocking writes. |
| `[ValidateInput(nameof(IsValid), "Message")]` | Display localized feedback while a named bool field/property, parameterless method or one-parameter method receiving the current value returns false. It never blocks writes; lookup/signature and invocation failures show diagnostics and go to the form failure reporter. |
| `[OnValueChanged(nameof(OnChanged))]` | Invoke a parameterless instance method after a successful value change. |
| `[Title("Heading", "Subtitle")]` | Add a heading above a field. |
| `[FoldoutGroup("Name")]`, `[BoxGroup("Name")]` | Collect members with the same group name under a collapsible heading or inside a titled box. Apply multiple group attributes to nest a member in ordered groups. |
| `[TabGroup("Set/Tab")]` | Assign a member to a named tab. The renderer keeps one selected tab per set in its render context. |
| `[HorizontalGroup("Name")]`, `[VerticalGroup("Name")]`, `[ColumnGroup("Name")]` | Place members in ordered horizontal, vertical or column layout groups. |
| `[TitleGroup("Name")]`, `[ToggleGroup("BooleanMember")]`, `[ButtonGroup("Name")]` | Place members in titled, boolean-controlled or action-styled groups. Toggle controllers must be bool fields or properties on the same object. |
| `[InfoBox("Message", InfoBoxType.Warning)]` | Show a localized info, warning or error callout above a field. |
| `[PropertySpace(before, after)]` | Add vertical space before or after a field. Both values are nonnegative pixel distances. |
| `[Indent(amount)]` | Indent a field row by the supplied pixel amount. |
| `[Decorator("Text")]` | Show localized helper text above a field. |
| `[Delayed]` | Mark a text editor for commit-on-confirm behavior. |
| `[MinMaxSlider(min, max)]` | Present a bounded numeric interval with slider controls. |
| `[Tooltip("Help")]` | Add hover help. |
| `[LabelText("Label")]` | Override a field or property's display label. |
| `[SuffixLabel("unit")]` | Show a short unit or qualifier after a value. |
| `[ProgressBar(min, max)]` | Show a numeric value as a bar scaled between the supplied bounds. |
| `[HideLabel]` | Give the editor the full row width. |
| `[GuiColor("#RRGGBB")]` | Tint the controls and nested content; float channel constructors are also available. |
| `[Button]`, `[ButtonGroup("Name")]` | Expose a public method as a form action and optionally place it in a named action group. |
| `[TextArea(minLines, maxLines)]` | Edit text in a growing multiline box, then scroll. |
| `[ListDrawerSettings(...)]` | Configure collection paging, drag reordering and index labels. |
| `[EnumLabel("Label")]` | Override an enum member's display name. |
| `[EnumButtons]` | Display an enum field/property as one horizontal button group; flags toggle independently. |
| `[EnumPaging]` | Add previous/next controls to the searchable enum dropdown. |
| `[ValueDropdown(nameof(Options))]` | Populate a typed value dropdown from an owner method or property returning `IEnumerable<ValueOption<T>>`; the provider runs at each frame build and its compiled accessor is cached by owner type. |
| `[TypeFilter(typeof(T))]` | Limit the runtime types shown as nested inline forms. |
| `[InlineEditor(false)]` | Keep a reference field out of the nested inline form renderer. |
| `[FilePath(".png", ".jpg")]` | Add a file picker filtered to the listed simple extensions; the path text remains editable. `[FilePath]` accepts any file. |
| `[FolderPath]` | Add a folder picker beside an editable path. |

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
