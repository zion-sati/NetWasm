// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Diagnostics;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Outlines;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Tests.Edits;

/// <summary>What the page gets of an edit, with real files and the real C# compiler. Only nwc is a stand-in.</summary>
public sealed class EditRunnerTests : IDisposable
{
    // Another process of a build would find an error wherever a text says so.
    private const string Analyzer = """
        using System.Collections.Immutable; using Microsoft.CodeAnalysis; using Microsoft.CodeAnalysis.CSharp; using Microsoft.CodeAnalysis.Diagnostics;
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class A : DiagnosticAnalyzer
        {
            static readonly DiagnosticDescriptor Rule = new("BAD1", "", "This is bad", "", DiagnosticSeverity.Error, true);
            static readonly DiagnosticDescriptor Odd = new("ODD1", "", "This is odd", "", DiagnosticSeverity.Warning, true);
            public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule, Odd);
            public override void Initialize(AnalysisContext context)
            {
                context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
                context.RegisterSyntaxNodeAction(static found =>
                {
                    var text = found.Node.ToString();
                    if (text.Contains("bad")) found.ReportDiagnostic(Diagnostic.Create(Rule, found.Node.GetLocation()));
                    if (text.Contains("odd")) found.ReportDiagnostic(Diagnostic.Create(Odd, found.Node.GetLocation()));
                }, SyntaxKind.StringLiteralExpression);
            }
        }
        """;

    private readonly TestFolder _folder = new();
    private readonly Page _page = new();
    private readonly Step _step = new();
    private readonly EditRunner _runner;
    private readonly Compiler _compiler;
    private readonly string _input;
    private SessionState _state;

    public EditRunnerTests()
    {
        _folder.WriteLibrary("tools/Analyzer.dll", Analyzer);
        _input = _folder.Write("App.csproj", "");
        Save("\"one\"");
        var project = _folder.Load(_folder.Arguments("/analyzer:tools/Analyzer.dll", "a.cs"));
        var (texts, files, outliner) = (new SourceTextReader(), new FileStateReader(), new AssemblyOutliner());
        var refresher = new SourceRefresher(files, new SourceReplacer(texts), new Pauser(), TimeProvider.System);
        var sources = refresher.Refresh(new(project, project.Sources.SyntaxTrees.ToImmutableDictionary(static tree => tree.FilePath, static _ => new SourceState(default, IsYoung: true))), CancellationToken.None);
        var built = TestFolder.Emit(new GeneratorRunner().Run(project));
        _state = new(_page.Build, ImmutableDictionary<string, FileState>.Empty.Add(_input, files.Read(_input)!.Value), built, new RewrittenAssemblyReader(outliner).Read(built, built), null, sources, built);
        _compiler = new(new EditStarter(new GeneratorRunner(), new AssemblyEmitter(new Win32ResourceFactory(), texts), new EditFinder()));
        _runner = new(new InputChecker(files), refresher, _compiler,
            new ProgramMaker(new QuickRewriter(outliner, new MethodReplacer()), _step, new RewrittenAssemblyReader(outliner)), new LibraryChecker(), _page, new BuildDiagnosticFormatter(CultureInfo.InvariantCulture));
    }

    public void Dispose() => _folder.Dispose();

    private void Save(string value) => _folder.Write("a.cs", $"public static class C {{ public static string M() => {value}; }}");

    private async Task<(EditOutcome Outcome, string Lines)> Run()
    {
        var result = await _runner.RunAsync(_state, TestContext.Current.CancellationToken);
        _state = result.State;
        return (result.Outcome, string.Join('\n', result.Lines));
    }

    [Fact]
    public async Task ThePageGetsAnEdit()
    {
        Save("\"two\"");

        Assert.Equal((EditOutcome.Placed, "nwc"), await Run());

        Assert.Equal(["two"], _page.Shows);
        Assert.Equal((EditOutcome.Nothing, ""), await Run());
        Assert.Equal(["two"], _page.Shows);
    }

    [Fact]
    public async Task WarningsStopNothing()
    {
        Save("\"odd\"");

        var (outcome, lines) = await Run();

        Assert.Equal((EditOutcome.Placed, "a.cs(1,53): warning ODD1: This is odd\nnwc"), (outcome, lines.Replace(_folder.Root + Path.DirectorySeparatorChar, "", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AnErrorOfAnAnalyzerHoldsAnEditUntilTheFix()
    {
        Save("\"bad\"");
        var (outcome, lines) = await Run();
        Assert.Equal(EditOutcome.Held, outcome);
        Assert.EndsWith("error BAD1: This is bad", lines, StringComparison.Ordinal);
        Assert.Equal(1, _page.Asked);

        Assert.Equal(EditOutcome.Nothing, (await Run()).Outcome);
        Save("1");
        (outcome, lines) = await Run();
        Assert.Equal(EditOutcome.Held, outcome);
        Assert.Contains("error CS0029", lines, StringComparison.Ordinal);
        // Without an assembly there is nothing for nwc.
        Assert.Equal(1, _page.Asked);
        Assert.Empty(_page.Shows);

        Save("\"fixed\"");
        Assert.Equal((EditOutcome.Placed, "nwc"), await Run());
        Assert.Equal(["fixed"], _page.Shows);
    }

    [Fact]
    public async Task AnEditThatIsUndoneNeedsNothing()
    {
        Save("\"bad\"");
        await Run();
        Save("\"one\"");
        Assert.Equal((EditOutcome.Shown, ""), await Run());
        Assert.Empty(_page.Shows);

        Save("\"two\"");
        await Run();
        Save("\"one\"");

        Assert.Equal(EditOutcome.Placed, (await Run()).Outcome);
        Assert.Equal(["two", "one"], _page.Shows);
    }

    // Such an answer would say that the page has the edit.
    [Theory]
    [InlineData("\"two\"", false)]
    [InlineData("\"bad\"", true)]
    public async Task WithoutAnAssemblyThereMustBeAnError(string value, bool held)
    {
        _compiler.GivesNothing = true;
        Save(value);

        if (held) Assert.Equal(EditOutcome.Held, (await Run()).Outcome);
        else Assert.Equal("The C# compiler gave neither an assembly nor an error.", (await Assert.ThrowsAsync<BuildNeededException>(Run)).Message);

        Assert.Equal(0, _page.Asked);
    }

    // A build gives nwc one library more. Without it the call would fail in the page.
    [Fact]
    public async Task AnotherLibraryNeedsABuild()
    {
        Save("System.Console.Title");

        Assert.Equal("The last build did not use System.Console.", (await Assert.ThrowsAsync<BuildNeededException>(Run)).Message);

        Assert.Equal(0, _page.Asked);
        Assert.Throws<ArgumentNullException>("built", () => new LibraryChecker().Check(null!, _state.Shown));
        Assert.Throws<ArgumentNullException>("edited", () => new LibraryChecker().Check(_state.Shown, null!));
    }

    // The libraries are compared only by name, so each of them has to be an input.
    [Fact]
    public async Task AnotherVersionOfALibraryNeedsABuild()
    {
        var library = _folder.WriteLibrary("Library.dll", "public class Library;");
        _state = _state with { Inputs = _state.Inputs.Add(library, new FileStateReader().Read(library)!.Value) };
        Save("\"two\"");
        Assert.Equal(EditOutcome.Placed, (await Run()).Outcome);

        _folder.WriteLibrary("Library.dll", "public class Library;", "2.0.0.0");
        Save("\"three\"");

        Assert.Equal($"{library} changed.", (await Assert.ThrowsAsync<BuildNeededException>(Run)).Message);
        Assert.Equal(["two"], _page.Shows);
    }

    // The page runs it already, so it has the error too.
    [Fact]
    public async Task WhatThePageRunsCanStillHaveAnError()
    {
        _folder.Write("a.cs", "public static class C { public static string M() => \"bad\"; }");
        var bad = TestFolder.Emit(new GeneratorRunner().Run(_folder.Load(_folder.Arguments("/analyzer:tools/Analyzer.dll", "a.cs"))));
        _state = _state with { Shown = bad };

        Assert.Equal(EditOutcome.Held, (await Run()).Outcome);
    }

    [Fact]
    public async Task OnlyTheNewestOfTwoSavesIsPlaced()
    {
        Save("\"two\"");
        _page.WhileItWorks = () => Save("\"three\"");

        Assert.Equal(EditOutcome.Placed, (await Run()).Outcome);

        Assert.Equal(2, _page.Asked);
        Assert.Equal(["three"], _page.Shows);
    }

    // The error is that of a text which is not there any more.
    [Fact]
    public async Task AFixDuringTheWorkCounts()
    {
        Save("\"bad\"");
        _page.WhileItWorks = () => Save("\"fixed\"");

        Assert.Equal((EditOutcome.Placed, "nwc"), await Run());
    }

    // Many programs empty a file before they write it. Neither its missing definitions nor its errors are the user's.
    [Theory]
    [InlineData("")]
    [InlineData("public static cl")]
    public async Task AFileThatIsStillBeingWrittenIsCompiledAgain(string part)
    {
        _folder.Write("a.cs", part);
        _compiler.WhenDone = () => Save("\"two\"");

        Assert.Equal((EditOutcome.Placed, "nwc"), await Run());

        Assert.Equal(["two"], _page.Shows);
    }

    [Theory]
    [InlineData("App.csproj", "App.csproj changed.")]
    [InlineData("a.cs", "a.cs is gone.")]
    public async Task ABuildIsNeededForAnotherFileThatChangesDuringTheWork(string name, string reason)
    {
        Save("\"two\"");
        _page.WhileItWorks = () =>
        {
            File.Delete(Path.Combine(_folder.Root, name));
            if (name == "App.csproj") _folder.Write(name, "changed");
        };

        Assert.EndsWith(reason, (await Assert.ThrowsAsync<BuildNeededException>(Run)).Message, StringComparison.Ordinal);
        Assert.Empty(_page.Shows);
    }

    [Fact]
    public async Task ABuildIsNeededForAnotherFileThatChangedBefore()
    {
        Save("\"two\"");
        _folder.Write("App.csproj", "changed");

        await Assert.ThrowsAsync<BuildNeededException>(Run);
        Assert.Equal(0, _page.Asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WhereNwcNeedsAWholeCompileAnErrorComesFirst(bool isBad)
    {
        Save(isBad ? "\"bad\"" : "\"two\"");
        _page.Refuses = true;

        if (isBad) Assert.Equal(EditOutcome.Held, (await Run()).Outcome);
        else Assert.Equal("no patch", (await Assert.ThrowsAsync<BuildNeededException>(Run)).Message);
    }

    // The refusal was that of a text which is not there any more.
    [Fact]
    public async Task ASaveWhileNwcRefusesIsTriedAgain()
    {
        Save("\"two\"");
        _page.Refuses = true;
        _page.WhileItWorks = () => Save("\"bad\"");

        Assert.Equal(EditOutcome.Held, (await Run()).Outcome);

        Assert.Equal(2, _page.Asked);
    }

    // The program after an edit of a definition. Before it there was only M.
    public static TheoryData<string> Definitions => new()
    {
        "public static class C { public static string M() => new Added().ToString(); } public sealed class Added { public override string ToString() => \"two\"; }",
        "public static class C { public static string M() => new Point(1, 2).ToString(); } public sealed record Point(int X, int Y) { public override string ToString() => \"two\"; }",
        "public static class C { public static string M() => typeof(Kind).IsEnum ? \"two\" : \"\"; } public enum Kind { One, Two }",
        "public static class C { public static string M() => Added(); static string Added() => \"two\"; }",
        "public static class C { public static string M() => _added; static readonly string _added = \"two\"; }",
        "public static class C { public const string Added = \"two\"; public static string M() => Added; }",
        "public static class C { public static string M() => Added; static string Added { get; } = \"two\"; }",
        "public static class C { public static string M() { Added += () => { }; return \"two\"; } static event System.Action Added; }",
        "public static class C { public static string M() => new System.Func<int, string>(x => \"two\")(1); }",
        "public static class C { public static string M() => Added(\"two\"); static T Added<T>(T value) where T : class => value; }",
        "public static class C { [System.Obsolete] public static string M() => \"two\"; }",
        "public static class C { public static string M(int added = 1) => \"two\"; }",
        "public static partial class C { public static string M() => \"two\"; } partial class C { static int _added = 1; }",
    };

    // The program is the C# compiler's output, as in a build.
    [Theory]
    [MemberData(nameof(Definitions))]
    public async Task WithoutALaterStepAnyDefinitionMayChange(string source)
    {
        var first = _state.Shown;
        _folder.Write("a.cs", source);

        Assert.Equal(EditOutcome.Placed, (await Run()).Outcome);

        Assert.Equal(["two"], _page.Shows);
        var compiled = TestFolder.Emit(new GeneratorRunner().Run(_folder.Load(_folder.Arguments("/analyzer:tools/Analyzer.dll", "a.cs"))));
        Assert.Equal(compiled.Assembly, _page.Last!.Assembly);
        Assert.Equal(compiled.Symbols, _page.Last.Symbols);

        // It goes as it came.
        Save("\"one\"");
        Assert.Equal((EditOutcome.Placed, "nwc"), await Run());
        Assert.Equal(first.Assembly, _page.Last.Assembly);
    }

    // The step does something with the new definition, and the next edit starts from that.
    [Theory]
    [MemberData(nameof(Definitions))]
    public async Task ALaterStepMakesAnotherDefinition(string source)
    {
        _state = _state with { XamlTask = NoTask };
        _folder.Write("a.cs", source);

        Assert.Equal(EditOutcome.Placed, (await Run()).Outcome);

        Assert.Equal(["two"], _page.Shows);
        Assert.Equal(1, _step.Runs);
        Assert.Same(_step.Made, _page.Last);
        Assert.Same(_state.Shown, _state.Last.Output);

        _folder.Write("a.cs", source.Replace("two", "ten", StringComparison.Ordinal));
        await Run();
        // A constant is a definition too.
        Assert.Equal((source.Contains("const", StringComparison.Ordinal) ? 2 : 1, "ten"), (_step.Runs, _page.Shows[^1]));
    }

    // A build shows them.
    [Fact]
    public async Task TheErrorsOfALaterStepAreThoseOfABuild()
    {
        _state = _state with { XamlTask = NoTask };
        _step.Fails = true;
        _folder.Write("a.cs", "public static class C { public static string M() => \"two\"; public static int N; }");

        Assert.Equal("no such type", (await Assert.ThrowsAsync<BuildNeededException>(Run)).Message);
        Assert.Equal(0, _page.Asked);
        Assert.NotSame(_state.Shown, _step.Made);
    }

    // The step was given another library by the build, or the next build would take one more.
    [Fact]
    public async Task WhatALaterStepMakesUsesNoOtherLibrary()
    {
        _state = _state with { XamlTask = NoTask };
        _folder.Write("a.cs", "public static class C { public static string M() => N; public static string N => System.Console.Title; }");

        Assert.Equal("The last build did not use System.Console.", (await Assert.ThrowsAsync<BuildNeededException>(Run)).Message);
        Assert.Equal((1, 0), (_step.Runs, _page.Asked));
    }

    // A text that is as young as this one is read again, and its state is known afterwards.
    [Fact]
    public async Task KnowsTheFilesAsTheyWereBeforeItPlaced()
    {
        Save("\"two\"");
        var file = Path.Combine(_folder.Root, "a.cs");
        _page.WhileItWorks = () => File.SetLastWriteTimeUtc(file, new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));

        await Run();

        Assert.Equal(1, _page.Asked);
        Assert.Equal(new(new FileStateReader().Read(file)!.Value, IsYoung: false), Assert.Single(_state.Sources.States).Value);
    }

    [Fact]
    public async Task StopsWithTheState()
    {
        Save("\"two\"");
        using var stop = new CancellationTokenSource();
        _page.WhileItWorks = stop.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _runner.RunAsync(_state, stop.Token));

        Assert.Equal(EditOutcome.Placed, (await Run()).Outcome);
    }

    private static readonly XamlTask NoTask = new("", ImmutableDictionary<string, string>.Empty, ImmutableDictionary<string, ImmutableArray<string>>.Empty);

    // Writes the program anew, as Avalonia's task does.
    private sealed class Step : IXamlTaskRunner
    {
        public int Runs { get; private set; }
        public bool Fails { get; set; }
        public EmittedAssembly? Made { get; private set; }

        public EmittedAssembly Run(EditBuild build, XamlTask task, EmittedAssembly source, CancellationToken cancellationToken)
        {
            Runs++;
            Assert.Same(NoTask, task);
            if (Fails) throw new NoFastEditsException("no such type");
            using var module = Mono.Cecil.ModuleDefinition.ReadModule(new MemoryStream([.. source.Assembly]), new() { ReadSymbols = true, SymbolReaderProvider = new Mono.Cecil.Cil.PortablePdbReaderProvider(), SymbolStream = new MemoryStream([.. source.Symbols]) });
            module.Types.Add(new("Compiled", "XamlLoader", Mono.Cecil.TypeAttributes.Public, module.TypeSystem.Object));
            var (assembly, symbols) = (new MemoryStream(), new MemoryStream());
            module.Write(assembly, new() { WriteSymbols = true, SymbolStream = symbols, SymbolWriterProvider = new Mono.Cecil.Cil.PortablePdbWriterProvider() });
            return Made = new([.. assembly.ToArray()], [.. symbols.ToArray()], []);
        }
    }

    private sealed class Compiler(IEditStarter edits) : IEditStarter
    {
        public Action? WhenDone { get; set; }
        public bool GivesNothing { get; set; }

        public async Task<StartedEdit> StartAsync(ProjectSources sources, CancellationToken cancellationToken)
        {
            var started = await edits.StartAsync(sources, cancellationToken);
            WhenDone?.Invoke();
            WhenDone = null;
            return GivesNothing ? started with { Output = started.Output with { Assembly = [] } } : started;
        }
    }

    // Runs what it gets, as the page does.
    private sealed class Page : IEditHandOver
    {
        public EditBuild Build { get; } = new("", ImmutableDictionary<string, FileState>.Empty, "App", new("", [], "", ImmutableDictionary<string, string>.Empty), new("", "", "", "", "", null, null, "", "", ""));
        public int Asked { get; private set; }
        public List<string> Shows { get; } = [];
        public EmittedAssembly? Last { get; private set; }
        public Action? WhileItWorks { get; set; }
        public bool Refuses { get; set; }

        public async Task<ImmutableArray<string>?> HandOverAsync(EditBuild build, EmittedAssembly assembly, Func<Task<bool>> mayPlace, CancellationToken cancellationToken)
        {
            Asked++;
            Assert.Same(Build, build);
            WhileItWorks?.Invoke();
            WhileItWorks = null;
            cancellationToken.ThrowIfCancellationRequested();
            if (Refuses) throw new BuildNeededException("no patch");
            if (!await mayPlace()) return null;
            var method = Assembly.Load([.. assembly.Assembly]).GetType("C")!.GetMethod("M")!;
            Shows.Add((string)method.Invoke(null, [.. method.GetParameters().Select(static parameter => parameter.DefaultValue)])!);
            Last = assembly;
            return ["nwc"];
        }
    }
}
