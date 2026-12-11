# Guinevere.TextShaping

Full OpenType text shaping for [Guinevere](https://github.com/MASS4ORG/Guinevere): ligatures, contextual alternates, mark positioning, kerning and complex scripts.

Without this package Guinevere uses its built-in `BasicTextShaper`, which skips shaping: one glyph per character from the font's character map, plus GPOS/kern pair kerning. Plug this package in to shape every text layout (labels, rich text, Markdown, editors):

```csharp
gui.TextShaper = ComplexTextShaper.Instance;
```

Layouts stay cached across frames. Kerning still follows `TextLayoutOptions.Kerning` and `TextSpanStyle.Kerning`.

For reproducible Korean glyph coverage, ship a Korean font with the game, register its file, and add it to the UI role's ordered family list.

```csharp
gui.Fonts.RegisterFile("App UI", "fonts/ui.ttf");
gui.Fonts.RegisterFile("App Korean", "fonts/korean.ttf");
gui.Fonts.SetRole(FontRole.Ui, "App UI, App Korean");
```

System family names can also appear in the list, but availability and coverage then depend on the machine.

The shaping engine is currently HarfBuzz, through `SkiaSharp.HarfBuzz`; it brings the HarfBuzzSharp native library for each platform.
