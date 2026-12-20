namespace Guinevere;

public static partial class EditorCommands
{
    static void RegisterLanguage()
    {
        RegisterNavigation();
        RegisterSignatureHelp();
        RegisterCodeActions();
        Register("rename", static state => state.BeginRename());
        Register("formatDocument", static state => state.FormatDocument());
        Register("formatSelection", static state => state.FormatSelection());
    }

    static void RegisterNavigation()
    {
        Register("goToDefinition", static state => state.RequestNavigation(NavigationKind.Definition));
        Register("goToTypeDefinition", static state => state.RequestNavigation(NavigationKind.TypeDefinition));
        Register("goToImplementation", static state => state.RequestNavigation(NavigationKind.Implementation));
        Register("goToReferences", static state => state.RequestNavigation(NavigationKind.References));
    }

    static void RegisterSignatureHelp()
    {
        Register("triggerSignatureHelp", static state => state.TriggerSignatureHelp());
        Register("nextSignature", static state => state.SignatureHelp?.MoveSignature(1));
        Register("previousSignature", static state => state.SignatureHelp?.MoveSignature(-1));
    }

    static void RegisterCodeActions()
    {
        Register("codeActions", static state => state.OpenCodeActionMenu());
        Register("nextCodeAction", static state => state.MoveCodeAction(1));
        Register("previousCodeAction", static state => state.MoveCodeAction(-1));
        Register("acceptCodeAction", static state => state.ChooseCodeAction(state.CodeActionSelected));
    }
}
