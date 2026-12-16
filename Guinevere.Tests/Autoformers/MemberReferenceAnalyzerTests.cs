using MASS4.Autoformers.Analyzer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Severity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Guinevere.Tests.Autoformers;

public class MemberReferenceAnalyzerTests
{
    static readonly Lazy<MetadataReference[]> References = new(static () =>
    {
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(static path => Path.GetFileName(path) is "System.Private.CoreLib.dll" or "System.Runtime.dll"
                or "System.Collections.dll" or "System.Linq.dll" or "netstandard.dll");
        return [.. platform.Append(typeof(MASS4.Attributes.ShowIfAttribute).Assembly.Location)
            .Append(typeof(global::Autoformers.ValueOption<int>).Assembly.Location)
            .Select(static path => MetadataReference.CreateFromFile(path))];
    });

    static async Task<string[]> Run(string source)
    {
        var compilation = CSharpCompilation.Create("Consumer",
            [CSharpSyntaxTree.ParseText("using System; using System.Collections.Generic; using Autoformers;\n"
                + "using MASS4.Attributes;\n" + source)], References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        Assert.Empty(compilation.GetDiagnostics().Where(static d => d.Severity == Severity.Error));
        var analyzers = compilation.WithAnalyzers([new MemberReferenceAnalyzer()]);
        var found = await analyzers.GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
        return [.. found.Select(static d => d.Id).Order()];
    }

    static Task<string[]> InClass(string members) => Run("public class C { " + members + " }");

    [Fact]
    public void DiagnosticsAreWarningsInTheAutoformersCategory()
    {
        Assert.All(Descriptors.All, static descriptor =>
        {
            Assert.Equal(Severity.Warning, descriptor.DefaultSeverity);
            Assert.Equal("Autoformers", descriptor.Category);
            Assert.False(string.IsNullOrWhiteSpace(descriptor.Description.ToString()));
        });
    }

    [Theory]
    [InlineData("[ShowIf(nameof(F))] public int A; bool F => true;")]
    [InlineData("[HideIf(\"F\")] public int A; static bool F;")]
    [InlineData("[EnableIf(\"F\")] public int A; bool F() => true;")]
    [InlineData("[DisableIf(\"F\")] public int A; string? F { get; }")]
    [InlineData("[ShowIf(\"F\")] public int A; int? F;")]
    [InlineData("[ShowIf(\"F\", 3)] public int A; int F;")]
    [InlineData("[ShowIf(\"F\", Kind.B)] public int A; Kind F; public enum Kind { A, B }")]
    [InlineData("[ShowIf(\"F\", \"x\")] public int A; object F = \"\";")]
    [InlineData("[ShowIf(\"F\")] [HideIf(\"G\")] public int A; bool F, G;")]
    [InlineData("[ShowIf(\"F\")] public void Act() { } bool F;")]
    public async Task ValidConditionsAreSilent(string members) => Assert.Empty(await InClass(members));

    [Theory]
    [InlineData("[ShowIf(\"Nope\")] public int A;", "AF0001")]
    [InlineData("[HideIf(\"$F\")] public int A; bool F;", "AF0001")]
    [InlineData("[EnableIf(\"F\")] public int A; int F;", "AF0002")]
    [InlineData("[DisableIf(\"F\")] public int A; bool F(int x) => true;", "AF0002")]
    [InlineData("[ShowIf(\"F\")] public int A; void F() { }", "AF0002")]
    [InlineData("[ShowIf(\"F\", 3)] public int A; string F = \"\";", "AF0002")]
    [InlineData("[ShowIf(\"F\", Kind.A)] public int A; int F; public enum Kind { A }", "AF0002")]
    public async Task InvalidConditionsAreReported(string members, string id) => Assert.Equal([id], await InClass(members));

    [Fact]
    public async Task ConditionsSeeBaseMembersButAnOverrideIsAmbiguousLikeTheRuntime()
    {
        Assert.Empty(await Run("public class B { private bool F; } public class C : B { [ShowIf(\"F\")] public int A; }"));
        Assert.Equal(["AF0002"], await Run("public class B { public virtual bool F => true; } "
            + "public class C : B { [ShowIf(\"F\")] public int A; public override bool F => false; }"));
    }

    [Theory]
    [InlineData("[BoxGroup(\"g\", VisibleIf = \"F\")] public int A; bool F;", 0)]
    [InlineData("[BoxGroup(\"g\", VisibleIf = \"$F\")] public int A; bool F => true;", 0)]
    [InlineData("[InfoBox(\"m\", InfoBoxType.Info, \"F\")] public int A; bool F;", 0)]
    [InlineData("[BoxGroup(\"g\", VisibleIf = \"Nope\")] public int A;", 1)]
    [InlineData("[BoxGroup(\"g\", VisibleIf = \"F\")] public int A; int F;", 2)]
    [InlineData("[InfoBox(\"m\", InfoBoxType.Info, \"Nope\")] public int A;", 1)]
    public async Task GroupAndInfoBoxVisibilityMembersAreChecked(string members, int id) =>
        Assert.Equal(id == 0 ? [] : [$"AF000{id}"], await InClass(members));

    [Theory]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; void Ch() { }")]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; void Ch(int a, int b) { }")]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; static void Ch(object a, object b) { }")]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; void Ch() { } void Ch(string a) { }")]
    [InlineData("[OnValueChanged(\"Ch\")] public int? A; void Ch(int? a, object b) { }")]
    public async Task ValidValueCallbacksAreSilent(string members) => Assert.Empty(await InClass(members));

    [Theory]
    [InlineData("[OnValueChanged(\"Nope\")] public int A;", "AF0001")]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; int Ch() => 0;", "AF0003")]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; void Ch(int a) { }", "AF0003")]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; void Ch(string a, string b) { }", "AF0003")]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; void Ch(ref int a, int b) { }", "AF0003")]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; void Ch<T>() { }", "AF0003")]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; void Ch() { } void Ch(int a, int b) { }", "AF0003")]
    [InlineData("[OnValueChanged(\"Ch\")] public int A; int Ch;", "AF0003")]
    public async Task InvalidValueCallbacksAreReported(string members, string id) => Assert.Equal([id], await InClass(members));

    [Theory]
    [InlineData("[OnCollectionChanged(\"Ch\")] public List<int> L = []; void Ch() { }")]
    [InlineData("[OnCollectionChanged(\"Ch\")] public List<int> L = []; void Ch(CollectionChange c) { }")]
    [InlineData("[OnCollectionChanged(\"Ch\")] public List<int> L = []; void Ch(CollectionChange c, IEnumerable<int> l) { }")]
    [InlineData("[OnCollectionChanged(\"Before\", \"After\")] public List<int> L = []; void Before() { } void After() { }")]
    public async Task ValidCollectionCallbacksAreSilent(string members) => Assert.Empty(await InClass(members));

    [Theory]
    [InlineData("[OnCollectionChanged(\"Nope\")] public List<int> L = [];", "AF0001")]
    [InlineData("[OnCollectionChanged(\"Ch\")] public List<int> L = []; void Ch(int c) { }", "AF0003")]
    [InlineData("[OnCollectionChanged(\"Ch\")] public List<int> L = []; void Ch(CollectionChange c, string l) { }", "AF0003")]
    [InlineData("[OnCollectionChanged(\"Ch\")] public List<int> L = []; int Ch() => 0;", "AF0003")]
    [InlineData("[OnCollectionChanged(\"Nope\", \"After\")] public List<int> L = []; void After() { }", "AF0001")]
    public async Task InvalidCollectionCallbacksAreReported(string members, string id) =>
        Assert.Equal([id], await InClass(members));

    [Theory]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok(int v) => true;")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok(int v, ref string m) => true;")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok(int v, ref string m, ref InfoBoxType? t) => true;")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok(object v, in string m) => true;")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok() => true;")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok => true;")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok;")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok(int v) => true; bool Ok(string v) => true;")]
    public async Task ValidValidatorsAreSilent(string members) => Assert.Empty(await InClass(members));

    [Theory]
    [InlineData("[ValidateInput(\"Nope\")] public int A;", "AF0001")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; static bool Ok(int v) => true;", "AF0004")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok(string v) => true;", "AF0004")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok(int v, string m) => true;", "AF0004")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok(int v, out string m) { m = \"\"; return true; }", "AF0004")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok(int v, ref string m, ref InfoBoxType t) => true;", "AF0004")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; int Ok(int v) => 0;", "AF0004")]
    [InlineData("[ValidateInput(\"Ok\")] public int A; bool Ok(int v) => true; bool Ok(object v) => true;", "AF0004")]
    public async Task InvalidValidatorsAreReported(string members, string id) => Assert.Equal([id], await InClass(members));

    [Theory]
    [InlineData("[ValueDropdown(\"Opts\")] public int A; IEnumerable<int> Opts() => [];")]
    [InlineData("[ValueDropdown(\"$Opts\")] public int A; static IEnumerable<int> Opts => [];")]
    [InlineData("[ValueDropdown(\"Opts\")] public int A; List<ValueOption<int>> Opts = [];")]
    [InlineData("[ValueDropdown(\"Opts\")] public string A = \"\"; string[] Opts = [];")]
    [InlineData("[ValueDropdown(\"Opts\")] public int A; System.Collections.IEnumerable Opts => new object[0];")]
    [InlineData("[ValueDropdown(\"Opts\")] public List<int> A = []; IEnumerable<int> Opts() => [];")]
    [InlineData("[ValueDropdown(\"Opts\")] public object A = \"\"; IEnumerable<string> Opts() => [];")]
    public async Task ValidDropdownProvidersAreSilent(string members) => Assert.Empty(await InClass(members));

    [Theory]
    [InlineData("[ValueDropdown(\"Nope\")] public int A;", "AF0001")]
    [InlineData("[ValueDropdown(\"Opts\")] public int A; IEnumerable<string> Opts() => [];", "AF0005")]
    [InlineData("[ValueDropdown(\"Opts\")] public int A; int Opts() => 0;", "AF0005")]
    [InlineData("[ValueDropdown(\"Opts\")] public int A; IEnumerable<int> Opts(int x) => [];", "AF0005")]
    [InlineData("[ValueDropdown(\"Opts\")] public int A; IEnumerable<int> Opts<T>() => [];", "AF0005")]
    [InlineData("[ValueDropdown(\"Opts\")] public List<int> A = []; IEnumerable<string> Opts() => [];", "AF0005")]
    public async Task InvalidDropdownProvidersAreReported(string members, string id) => Assert.Equal([id], await InClass(members));

    [Theory]
    [InlineData("[TypeFilter(\"Types\")] public object A = \"\"; IEnumerable<Type> Types() => [];")]
    [InlineData("[TypeFilter(\"$Types\")] public object A = \"\"; Type[] Types = [];")]
    [InlineData("[TypeFilter(\"Types\")] public object A = \"\"; List<Type> Types => [];")]
    [InlineData("[TypeFilter(typeof(string))] public object A = \"\";")]
    public async Task ValidTypeFiltersAreSilent(string members) => Assert.Empty(await InClass(members));

    [Theory]
    [InlineData("[TypeFilter(\"Nope\")] public object A = \"\";", "AF0001")]
    [InlineData("[TypeFilter(\"Types\")] public object A = \"\"; static IEnumerable<Type> Types = [];", "AF0006")]
    [InlineData("[TypeFilter(\"Types\")] public object A = \"\"; List<string> Types = [];", "AF0006")]
    [InlineData("[TypeFilter(\"Types\")] public object A = \"\"; IEnumerable<Type> Types(int x) => [];", "AF0006")]
    public async Task InvalidTypeFiltersAreReported(string members, string id) => Assert.Equal([id], await InClass(members));

    [Theory]
    [InlineData("[ListDrawerSettings(CustomAddFunction = \"Make\")] public List<int> L = []; int Make() => 0;")]
    [InlineData("[ListDrawerSettings(CustomAddFunction = \"Make\")] public List<int> L = []; static void Make() { }")]
    [InlineData("[ListDrawerSettings(CustomRemoveIndexFunction = \"Rm\")] public List<int> L = []; void Rm(int i) { }")]
    [InlineData("[ListDrawerSettings(CustomRemoveElementFunction = \"Rm\")] public List<int> L = []; void Rm(int e) { }")]
    [InlineData("[ListDrawerSettings(CustomRemoveElementFunction = \"Rm\")] public List<int> L = []; void Rm(object e) { }")]
    [InlineData("[ListDrawerSettings(CustomAddFunction = \"Make\")] public int NotAList; void Make() { }")]
    public async Task ValidListFunctionsAreSilent(string members) => Assert.Empty(await InClass(members));

    [Theory]
    [InlineData("[ListDrawerSettings(CustomAddFunction = \"Nope\")] public List<int> L = [];", "AF0001")]
    [InlineData("[ListDrawerSettings(CustomAddFunction = \"Make\")] public List<int> L = []; string Make() => \"\";", "AF0007")]
    [InlineData("[ListDrawerSettings(CustomAddFunction = \"Make\")] public List<int> L = []; int Make(int x) => 0;", "AF0007")]
    [InlineData("[ListDrawerSettings(CustomRemoveIndexFunction = \"Rm\")] public List<int> L = []; void Rm(string i) { }", "AF0007")]
    [InlineData("[ListDrawerSettings(CustomRemoveIndexFunction = \"Rm\")] public List<int> L = []; int Rm(int i) => 0;", "AF0007")]
    [InlineData("[ListDrawerSettings(CustomRemoveElementFunction = \"Rm\")] public List<int> L = []; void Rm(string e) { }", "AF0007")]
    [InlineData("[ListDrawerSettings(CustomRemoveElementFunction = \"Nope\")] public List<int> L = [];", "AF0001")]
    public async Task InvalidListFunctionsAreReported(string members, string id) => Assert.Equal([id], await InClass(members));

    [Theory]
    [InlineData("[MinValue(\"Low\")] public int A; int Low => 0;")]
    [InlineData("[MaxValue(\"$Hi\")] public double A; static double Hi() => 1;")]
    [InlineData("[Range(\"Lo\", \"Hi\")] public float A; float Lo; float? Hi;")]
    [InlineData("[Range(0, \"Hi\")] public float A; decimal Hi;")]
    [InlineData("[MinValue(\"Low\")] public int A; string Low = \"1\";")]
    [InlineData("[MinValue(5)] public int A;")]
    public async Task ValidBoundGettersAreSilent(string members) => Assert.Empty(await InClass(members));

    [Theory]
    [InlineData("[MinValue(\"Nope\")] public int A;", "AF0001")]
    [InlineData("[Range(0, \"Nope\")] public float A;", "AF0001")]
    [InlineData("[MinValue(\"Low\")] public int A; char Low;", "AF0008")]
    [InlineData("[MaxValue(\"Hi\")] public int A; DateTime Hi;", "AF0008")]
    [InlineData("[Range(\"Lo\", 5)] public float A; void Lo() { }", "AF0008")]
    [InlineData("[MinValue(\"Low\")] public int A; int Low(int x) => 0;", "AF0008")]
    public async Task InvalidBoundGettersAreReported(string members, string id) => Assert.Equal([id], await InClass(members));

    [Fact]
    public async Task ReportsOnTheMemberNameArgument()
    {
        const string source = "using MASS4.Attributes;\npublic class C { [ShowIf(\"Nope\")] public int A; }";
        var compilation = CSharpCompilation.Create("Consumer", [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            References.Value);
        var diagnostic = Assert.Single(await compilation.WithAnalyzers([new MemberReferenceAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken));

        Assert.Equal("\"Nope\"", source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
        Assert.Contains("Nope", diagnostic.GetMessage());
    }
}
