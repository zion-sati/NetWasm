// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Diagnostics;

namespace NetWasm.FastEdits.Tests.Diagnostics;

public sealed partial class EditFinderTests
{
    public static TheoryData<string> Names => [.. SeverityCase.All.Select(static one => one.Name)];

    public static TheoryData<string> NamesForABuild => [.. SeverityCase.OnlyForABuild.Select(static one => one.Name)];

    [GeneratedRegex(@"^(?:(.*?)\((\d+),(\d+)\): |CSC : )?(warning|error) (\w+): (.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Line { get; }

    // Severity, name, text and place of each, as a build prints them.
    private static string[] Read(string output) =>
        [.. Line.Matches(output).Select(static line => $"{line.Groups[4]} {line.Groups[5]} {line.Groups[1]}({line.Groups[2]},{line.Groups[3]}) {line.Groups[6]}").Distinct().Order(StringComparer.Ordinal)];

    private static Task<EditFindings> Find(TestFolder folder, string[] arguments, CancellationToken cancellationToken) => Find(folder.Load(arguments), cancellationToken);

    private static async Task<EditFindings> Find(LoadedProject loaded, CancellationToken cancellationToken)
    {
        var project = new GeneratorRunner().Run(loaded);
        var emitted = Task.Run(() => TestFolder.Emit(project), cancellationToken);
        return await new EditFinder().FindAsync(project, emitted, cancellationToken);
    }

    private static string[] Read(EditFindings findings) => Read(string.Join('\n', findings.Shown.Select(new BuildDiagnosticFormatter(CultureInfo.InvariantCulture).Format)));

    [Theory]
    [MemberData(nameof(Names))]
    public async Task FindsWhatTheCompilerPrints(string name)
    {
        using var folder = new TestFolder();
        var arguments = SeverityCase.All.Single(one => one.Name == name).Write(folder);

        var findings = await Find(folder, arguments, TestContext.Current.CancellationToken);

        var (ok, output) = folder.Compile(arguments);
        Assert.Equal(Read(output), Read(findings));
        Assert.Equal(ok, !findings.HasErrors);
    }

    // The SDK's analyzers keep the configuration that they got with the files of the first compilation.
    [Theory]
    [MemberData(nameof(Names))]
    public async Task FindsTheSameOfAnEdit(string name)
    {
        using var folder = new TestFolder();
        var one = SeverityCase.All.Single(one => one.Name == name);
        var arguments = one.Write(folder);
        folder.Write("A.cs", "class Before { }\n");
        var before = folder.Load(arguments);
        await Find(before, TestContext.Current.CancellationToken);
        folder.Write("A.cs", one.Source);
        var edited = new SourceReplacer(new SourceTextReader()).Replace(before, new HashSet<string> { Path.Combine(folder.Root, "A.cs") });

        var findings = await Find(edited, TestContext.Current.CancellationToken);

        Assert.Equal(Read(folder.Compile(arguments).Output), Read(findings));
    }

    [Fact]
    public async Task PrintsOneWarningThatTheCompilerKeepsToItself()
    {
        using var folder = new TestFolder();
        var arguments = SeverityCase.WithAnExtraWarning.Write(folder);

        var findings = Read(await Find(folder, arguments, TestContext.Current.CancellationToken));

        Assert.StartsWith("warning CA1014 (,) ", Assert.Single(findings.Except(Read(folder.Compile(arguments).Output))), StringComparison.Ordinal);
        // With an error log it prints it too.
        Assert.Equal(Read(folder.Compile([.. arguments, "/errorlog:out/log.json"]).Output), findings);
    }

    [Theory]
    [MemberData(nameof(NamesForABuild))]
    public async Task LeavesTheRestToABuild(string name)
    {
        using var folder = new TestFolder();
        var arguments = SeverityCase.OnlyForABuild.Single(one => one.Name == name).Write(folder);

        await Assert.ThrowsAsync<BuildNeededException>(() => Find(folder, arguments, TestContext.Current.CancellationToken));

        Assert.True(folder.Compile(arguments).Ok);
    }

    // What only shows when the assembly is written, and what a generator says at each stage.
    [Theory]
    [InlineData("Warning", "class Fine { int unused; static extern void N(); }", true)]
    [InlineData("Warning", "class Fine { int unused; static extern void N(); }", false)]
    [InlineData("Warning", "class Fine { Missing M; int unused; }", false)]
    [InlineData("Warning", "class Fine { int M( => 1; }", false)]
    [InlineData("Error", "class Fine { int unused; }", false)]
    public async Task FindsWhatEachStageFinds(string severity, string source, bool lacksAResource)
    {
        using var folder = new TestFolder();
        folder.WriteLibrary("Analyzers.dll", TestAnalyzers.Source);
        folder.WriteLibrary("Generator.dll", $$"""
            using Microsoft.CodeAnalysis;
            [Generator] public sealed class G : IIncrementalGenerator
            {
                public void Initialize(IncrementalGeneratorInitializationContext context) => context.RegisterSourceOutput(context.CompilationProvider, static (output, _) =>
                    output.ReportDiagnostic(Diagnostic.Create(new DiagnosticDescriptor("XG", "t", "m", "c", DiagnosticSeverity.{{severity}}, true), Location.None)));
            }
            """);
        folder.Write("A.cs", source);
        var arguments = folder.Arguments("/fullpaths", "/analyzer:Analyzers.dll", "/analyzer:Generator.dll", "A.cs");
        if (lacksAResource) arguments = [.. arguments, "/resource:missing.txt"];

        var findings = await Find(folder, arguments, TestContext.Current.CancellationToken);

        var (ok, output) = folder.Compile(arguments);
        Assert.Equal(Read(output), Read(findings));
        Assert.Equal(ok, !findings.HasErrors);
    }

    [Fact]
    public async Task EndsWhenAnotherEditComes()
    {
        using var folder = new TestFolder();
        var arguments = SeverityCase.All[0].Write(folder);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Find(folder, arguments, new CancellationToken(canceled: true)));
    }

    [Fact]
    public void WritesALineAsABuildDoes()
    {
        var formatter = new BuildDiagnosticFormatter(CultureInfo.InvariantCulture);
        var descriptor = new DiagnosticDescriptor("X1", "t", "a message", "c", DiagnosticSeverity.Error, true);
        var tree = CSharpSyntaxTree.ParseText("\n  class C { }", path: "/p/a.cs", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("CSC : error X1: a message", formatter.Format(Diagnostic.Create(descriptor, Location.None)));
        Assert.Equal("/p/a.cs(2,3): error X1: a message", formatter.Format(Diagnostic.Create(descriptor, Location.Create(tree, new TextSpan(3, 5)))));
    }
}
