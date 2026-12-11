using Guinevere;

namespace Controls01;

public abstract partial class Program
{
    static bool _checkbox1;
    static bool _checkbox2 = true;
    static bool _toggle1;
    static bool _toggle2 = true;
    static string _textInput = "Hello World";
    static string _passwordInput = "monkey123";
    static string _rightAlignmentInput = "Right";
    static float _numberField = 42.5f;
    static string _textArea =
        "This is a\nmultiline\ntext area\nThis is a\nmultiline\ntext area\nThis is a\nmultiline\ntext area";
    static string _localizedJapanese = "今日は晴れです";
    static string _localizedKorean = "한글 한글";
    static string _localizedRtl = "ABC שלום 123 سلام";

    static void TextInputsContent(Gui gui)
    {
        using (gui.Node().Expand().Padding(5).Enter())
        {
            gui.ScrollY();
            Section(gui, "Single-line Inputs", () => TextInputRow(gui));
            Section(gui, "Numbers", () => NumberControlsRow(gui));
            Section(gui, "Text Area", () => TextAreaRow(gui));
            Section(gui, "Localization", () => LocalizationRow(gui));
        }
    }

    static void TextInputRow(Gui gui)
    {
        gui.SetTextColor(Token(gui, "text"));
        using (gui.Node().Direction(Axis.Horizontal).Wrap(1).Enter())
        {
            gui.DrawText("Regular Text").Width(150);
            gui.TextInput(ref _textInput, placeholder: "Enter text here...");
        }

        using (gui.Node().Direction(Axis.Horizontal).Wrap(1).Enter())
        {
            gui.DrawText("Password").Width(150);
            gui.PasswordInput(ref _passwordInput, placeholder: "Password");
            gui.DrawText(_passwordInput).Width(150);
        }

        using (gui.Node().Direction(Axis.Horizontal).Wrap(1).Enter())
        {
            gui.DrawText("Alignment").Width(150);
            gui.TextInput(ref _rightAlignmentInput, placeholder: "Right").AlignContentX(1f);
        }

        var readOnly = _textInput;
        gui.TextInput(ref readOnly, placeholder: "Disabled/Read only", enabled: false);
    }

    static void NumberControlsRow(Gui gui)
    {
        gui.SetTextColor(Token(gui, "text"));
        gui.NumberField(ref _numberField, step: 0.25f, min: 0f, max: 100f).AlignContentX(1f);
        gui.Slider(ref _numberField, step: 0.25f, min: 0f, max: 100f, showValue: true);
        gui.Slider(ref _numberField, step: 0.25f, min: 0f, max: 100f);
        gui.DrawText("Share value", size: 12).ExpandWidth();
    }

    static void TextAreaRow(Gui gui)
    {
        gui.TextArea(ref _textArea, placeholder: "Enter multiline text...").Height(90);
    }
}
