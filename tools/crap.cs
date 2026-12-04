#!/usr/bin/env dotnet
// Reports CRAP scores for methods in the Cobertura coverage `./build.sh test` writes,
// scoped to the methods changed since a git base, whole changed files, or the whole
// repository. CRAP = complexity² × (1 − coverage)³ + complexity.
// Only methods whose CRAP score exceeds --max are printed; exits 1 if any do.
//
// Usage: dotnet run tools/crap.cs -- [--base <ref>] [--max <n>] [--coverage <file>] [--scope <scope>] [--top <n>]
//   --base       git ref to diff against, working tree and untracked files included (default: main)
//   --max        highest acceptable CRAP score; methods at or below are omitted (default: 15)
//   --coverage   Cobertura file (default: .artifacts/tests/coverage.xml)
//   --scope      methods (default) = only methods whose lines changed since --base;
//                files = every method of every changed file;
//                all = every covered method in the repository, git not consulted at all
//   --top        only print the N worst over-limit methods (default: all); summary still counts every one

using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var baseRef = Option("--base") ?? "main";
var limit = double.TryParse(Option("--max") ?? "15", NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedLimit)
    ? parsedLimit
    : 15;
var coveragePath = Option("--coverage") ?? ".artifacts/tests/coverage.xml";
var scope = (Option("--scope") ?? "methods").ToLowerInvariant();
if (scope is not ("methods" or "files" or "all"))
{
    Console.Error.WriteLine($"Unknown --scope '{scope}'; expected methods, files or all.");
    return 2;
}

var top = int.TryParse(Option("--top") ?? "0", NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedTop) && parsedTop > 0
    ? parsedTop
    : (int?)null;

var wholeRepo = scope == "all";
var wholeFiles = scope != "methods";

var repository = Git("rev-parse", "--show-toplevel").Trim();
var changed = wholeRepo ? null : ChangedRanges(repository, baseRef);
if (!File.Exists(coveragePath))
{
    Console.Error.WriteLine($"No coverage at {coveragePath}; run ./build.sh test first.");
    return 2;
}

var rows = new List<(double Crap, int Complexity, double Coverage, string Location, string Method)>();
var considered = 0;
foreach (var type in XDocument.Load(coveragePath).Descendants("class"))
{
    var file = Path.GetFullPath((string?)type.Attribute("filename") ?? "");
    List<(int Start, int End)>? ranges = null;
    if (changed is not null && !changed.TryGetValue(file, out ranges))
    {
        continue;
    }

    foreach (var method in type.Descendants("method"))
    {
        var lines = method.Descendants("line").Select(line => (int)line.Attribute("number")!).ToList();
        if (lines.Count == 0)
        {
            continue;
        }

        var (first, last) = (lines.Min(), lines.Max());
        if (!wholeFiles && ranges is not null && !ranges.Any(range => range.Start <= last && range.End >= first))
        {
            continue;
        }

        considered++;
        var coverage = Number(method, "line-rate");
        var complexity = (int)Number(method, "complexity");
        var crap = (complexity * complexity * Math.Pow(1 - coverage, 3)) + complexity;
        if (crap <= limit)
        {
            continue;
        }

        var name = $"{ShortName((string)type.Attribute("name")!)}::{(string)method.Attribute("name")!}";
        rows.Add((crap, complexity, coverage, $"{Path.GetRelativePath(repository, file)}:{first}", name));
    }
}

var ordered = rows.OrderByDescending(row => row.Crap).ThenBy(row => row.Location, StringComparer.Ordinal).ToList();
var shown = top is null ? ordered : ordered.Take(top.Value).ToList();

Console.WriteLine($"{"CRAP",7} {"cc",3} {"cov",5}  method ({(wholeRepo ? "whole repository" : $"changed since {baseRef}")})");
foreach (var row in shown)
{
    Console.WriteLine($"{row.Crap,7:F1} {row.Complexity,3} {row.Coverage,5:P0}  {row.Method}  {row.Location}");
}

if (top is not null && ordered.Count > shown.Count)
{
    Console.WriteLine($"... {ordered.Count - shown.Count} more over-limit method(s) not shown (--top {top.Value}).");
}

Console.WriteLine(considered == 0
    ? "No covered methods in scope."
    : rows.Count == 0
        ? $"{considered} method(s) in scope, none over {limit.ToString(CultureInfo.InvariantCulture)}."
        : $"{considered} method(s) in scope, {rows.Count} over {limit.ToString(CultureInfo.InvariantCulture)}.");
return rows.Count == 0 ? 0 : 1;

string? Option(string name)
{
    var index = Array.IndexOf(args, name);
    if (index < 0 || index + 1 >= args.Length)
    {
        return null;
    }

    var value = args[index + 1];
    // Treat a following flag as "no value given" rather than a bogus value.
    return value.StartsWith("--", StringComparison.Ordinal) ? null : value;
}

static double Number(XElement element, string attribute) =>
    double.Parse((string?)element.Attribute(attribute) ?? "0", CultureInfo.InvariantCulture);

// Drops the namespace and turns compiler-generated nesting (Outer/<>c__DisplayClass) into something readable.
static string ShortName(string fullName)
{
    var outer = fullName.Split('/')[0];
    var simple = outer[(outer.LastIndexOf('.') + 1)..];
    return fullName.Contains('/') ? simple + "/" + fullName[(fullName.IndexOf('/') + 1)..] : simple;
}

// Changed line ranges per absolute .cs path: diff hunks against the base, plus untracked files whole.
static Dictionary<string, List<(int Start, int End)>> ChangedRanges(string repository, string baseRef)
{
    var ranges = new Dictionary<string, List<(int Start, int End)>>(StringComparer.Ordinal);
    var hunk = new Regex(@"^@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@");
    List<(int, int)>? current = null;
    foreach (var line in Git("diff", "-U0", "--no-color", "--no-ext-diff", baseRef, "--", "*.cs").Split('\n'))
    {
        if (line.StartsWith("+++ ", StringComparison.Ordinal))
        {
            current = line == "+++ /dev/null" ? null : For(ranges, Path.Combine(repository, line[6..]));
            continue;
        }

        if (current is null || hunk.Match(line) is not { Success: true } match)
        {
            continue;
        }

        var start = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var count = match.Groups[2].Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
        // A pure deletion still changes the method around it: mark the line it happened at.
        current.Add((start, start + Math.Max(count, 1) - 1));
    }

    foreach (var file in Git("ls-files", "--others", "--exclude-standard", "--", "*.cs").Split('\n'))
    {
        if (file.Length > 0)
        {
            For(ranges, Path.Combine(repository, file)).Add((1, int.MaxValue));
        }
    }

    return ranges;
}

static List<(int Start, int End)> For(Dictionary<string, List<(int Start, int End)>> ranges, string path)
{
    path = Path.GetFullPath(path);
    if (!ranges.TryGetValue(path, out var list))
    {
        ranges[path] = list = [];
    }

    return list;
}

static string Git(params string[] arguments)
{
    var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, UseShellExecute = false };
    foreach (var argument in arguments)
    {
        start.ArgumentList.Add(argument);
    }

    using var process = Process.Start(start)!;
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return output;
}
