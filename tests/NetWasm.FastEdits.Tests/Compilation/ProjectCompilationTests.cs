// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Tests.Compilation;

/// <summary>From a build's arguments to an assembly: always the bytes that the C# compiler's own program writes.</summary>
public sealed class ProjectCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;
        public static class C
        {
            public static int Line([CallerLineNumber] int line = 0) => line;
            public static string Text(int number) { var text = $"{number}: {Line()}"; return text; }
        }
        """;

    private const string CountingGenerator = """
        using Microsoft.CodeAnalysis; using Microsoft.CodeAnalysis.CSharp.Syntax;
        [Generator] public sealed class G : IIncrementalGenerator
        {
            public void Initialize(IncrementalGeneratorInitializationContext context)
            {
                context.RegisterSourceOutput(context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is MethodDeclarationSyntax, static (found, _) => ((MethodDeclarationSyntax)found.Node).Identifier.Text).Collect(),
                    static (output, names) => output.AddSource("names.cs", $"static class Names {{ public const string All = \"{string.Join(",", names)}\"; }}"));
                context.RegisterSourceOutput(context.AdditionalTextsProvider.Collect(),
                    static (output, files) => output.AddSource("files.cs", $"static class Files {{ public const int Count = {files.Length}; }}"));
            }
        }
        """;

    private readonly SourceTextReader _texts = new();
    private readonly GeneratorRunner _generators = new();

    [Theory]
    [InlineData("/optimize+")]
    [InlineData("/checked+", "/unsafe+", "/nullable:enable", "/define:DEBUG;TRACE")]
    [InlineData("/pathmap:{0}=/_/")]
    [InlineData("/pdb:out/App.pdb", "/embed:a.cs", "/embed:note.txt")]
    [InlineData("/resource:note.txt,Note", "/linkresource:note.txt,Link")]
    [InlineData("/sourcelink:link.json")]
    [InlineData("/nowin32manifest")]
    [InlineData("/win32manifest:app.manifest")]
    [InlineData("/target:exe", "/main:P", "p.cs")]
    // A build puts no quotes around such a name.
    [InlineData("/target:exe", "/main:P", "the program.cs", "/additionalfile:\"a note.txt\"")]
    [InlineData("/target:winexe", "/main:P", "p.cs")]
    [InlineData("/analyzerconfig:.editorconfig", "/additionalfile:note.txt")]
    [InlineData("/publicsign+", "/keyfile:key.snk")]
    public void WritesWhatTheCompilerWrites(params string[] options)
    {
        using var folder = new TestFolder();
        folder.Write("a.cs", Source);
        folder.Write("p.cs", "static class P { static void Main() { } }");
        folder.Write("the program.cs", "static class P { static void Main() { } }");
        folder.Write("note.txt", "a note");
        folder.Write("a note.txt", "a note");
        folder.Write("link.json", """{"documents":{"/_/*":"https://example.com/*"}}""");
        folder.Write("app.manifest", """<assembly xmlns="urn:schemas-microsoft-com:asm.v1" manifestVersion="1.0" />""");
        folder.Write(".editorconfig", "[*.cs]\ndotnet_diagnostic.CS0219.severity = none");
        using (var key = new RSACryptoServiceProvider(2048)) File.WriteAllBytes(Path.Combine(folder.Root, "key.snk"), key.ExportCspBlob(includePrivateParameters: true));
        var arguments = folder.Arguments([.. options.Select(option => option.Replace("{0}", folder.Root + Path.DirectorySeparatorChar, StringComparison.Ordinal)), "a.cs"]);

        folder.AssertAsTheCompiler(arguments, TestFolder.Emit(_generators.Run(folder.Load(arguments))));
    }

    [Fact]
    public void WritesAWin32ResourceFileAndAnIcon()
    {
        using var folder = new TestFolder();
        folder.Write("a.cs", Source);
        // An empty resource, which every such file begins with, and an icon of one pixel.
        File.WriteAllBytes(Path.Combine(folder.Root, "app.res"), [0, 0, 0, 0, 32, 0, 0, 0, 255, 255, 0, 0, 255, 255, 0, 0, .. new byte[16]]);
        byte[] pixel = [40, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0, 1, 0, 32, 0, .. new byte[24], 1, 2, 3, 255, 0, 0, 0, 0];
        File.WriteAllBytes(Path.Combine(folder.Root, "app.ico"), [0, 0, 1, 0, 1, 0, 1, 1, 0, 0, 1, 0, 32, 0, (byte)pixel.Length, 0, 0, 0, 22, 0, 0, 0, .. pixel]);
        foreach (var option in new[] { "/win32res:app.res", "/win32icon:app.ico" })
        {
            var arguments = folder.Arguments(option, "a.cs");
            folder.AssertAsTheCompiler(arguments, TestFolder.Emit(_generators.Run(folder.Load(arguments))));
        }
    }

    // Edit after edit in the same loaded project, with a generator whose output follows the sources.
    [Fact]
    public void AnEditGivesWhatABuildOfItGives()
    {
        using var folder = new TestFolder();
        folder.WriteLibrary("Generator.dll", CountingGenerator);
        var edited = folder.Write("a.cs", Source);
        folder.Write("b.cs", "static class B { static int Unchanged() => Files.Count; }");
        folder.Write("note.txt", "a note");
        var arguments = folder.Arguments("/analyzer:Generator.dll", "/additionalfile:note.txt", "a.cs", "b.cs");
        var generated = _generators.Run(folder.Load(arguments));
        Assert.Empty(generated.Project.Analyzers);
        folder.AssertAsTheCompiler(arguments, TestFolder.Emit(generated));

        foreach (var text in new[] { Source.Replace(": {", " = {", StringComparison.Ordinal), "\n" + Source, Source.Replace("Text(", "Other(", StringComparison.Ordinal), Source })
        {
            folder.Write("a.cs", text);
            var before = generated;
            generated = _generators.Run(new SourceReplacer(_texts).Replace(generated.Project, new HashSet<string> { edited }));

            folder.AssertAsTheCompiler(arguments, TestFolder.Emit(generated));
            // Only what the edit changes is made again.
            Assert.Same(before.Generated.Single(IsFiles), generated.Generated.Single(IsFiles));
            Assert.Same(before.Project.Sources.SyntaxTrees[1], generated.Project.Sources.SyntaxTrees[1]);
        }

        static bool IsFiles(SyntaxTree tree) => tree.FilePath.EndsWith("files.cs", StringComparison.Ordinal);
    }

    [Fact]
    public void OneTextUnderTwoNamesIsTwoFiles()
    {
        using var folder = new TestFolder();
        folder.WriteLibrary("Generator.dll", """
            using Microsoft.CodeAnalysis; using Microsoft.CodeAnalysis.Text;
            [Generator] public sealed class G : IIncrementalGenerator
            {
                private static readonly SourceText Text = SourceText.From("// the same", System.Text.Encoding.UTF8);
                public void Initialize(IncrementalGeneratorInitializationContext context) => context.RegisterSourceOutput(context.CompilationProvider, static (output, _) =>
                {
                    output.AddSource("one.cs", Text);
                    output.AddSource("two.cs", Text);
                });
            }
            """);
        folder.Write("a.cs", Source);
        var arguments = folder.Arguments("/analyzer:Generator.dll", "a.cs");

        var generated = _generators.Run(folder.Load(arguments));

        Assert.Equal(["one.cs", "two.cs"], generated.Generated.Select(static tree => Path.GetFileName(tree.FilePath)));
        folder.AssertAsTheCompiler(arguments, TestFolder.Emit(generated));
    }

    // Tells all it is given: the texts of files, and the configuration of the project and of each file.
    private const string TellingGenerator = """
        using System.Linq; using Microsoft.CodeAnalysis; using Microsoft.CodeAnalysis.CSharp; using Microsoft.CodeAnalysis.Diagnostics;
        [Generator] public sealed class G : IIncrementalGenerator
        {
            static string All(AnalyzerConfigOptions options) => string.Join(";", options.Keys.OrderBy(key => key).Select(key => key + "=" + (options.TryGetValue(key, out var value) ? value : "?")));
            public void Initialize(IncrementalGeneratorInitializationContext context) => context.RegisterSourceOutput(
                context.CompilationProvider.Combine(context.AdditionalTextsProvider.Collect()).Combine(context.AnalyzerConfigOptionsProvider), static (output, all) =>
                {
                    var ((sources, files), options) = all;
                    var told = new[] { "global " + All(options.GlobalOptions) }.Concat(sources.SyntaxTrees.Select(tree => tree.FilePath + " " + All(options.GetOptions(tree))))
                        .Concat(files.Select(file => file.Path + " " + file.GetText() + " " + file.GetText().Encoding?.WebName + " " + All(options.GetOptions(file))));
                    output.AddSource("told.cs", "class Told { public const string All = " + SymbolDisplay.FormatLiteral(string.Join("|", told), true) + "; }");
                });
        }
        """;

    // "\u00e9" in the encodings that a project can have.
    [Theory]
    [InlineData("utf-8", false)]
    [InlineData("utf-8", true)]
    [InlineData("utf-16", true)]
    [InlineData("utf-16BE", true)]
    [InlineData("iso-8859-1", false, "/codepage:28591")]
    [InlineData("iso-8859-1", false, "/codepage:65001")]
    [InlineData("utf-8", true, "/codepage:28591")]
    public void ReadsEachFileAsTheCompilerReadsIt(string encoding, bool isMarked, params string[] options)
    {
        using var folder = new TestFolder();
        folder.WriteLibrary("Generator.dll", TellingGenerator);
        Write("a.cs", "class C { const string S = \"\u00e9\"; }");
        Write("note.txt", "\u00e9");
        // The C# compiler has one encoding for this one.
        folder.Write(".editorconfig", "[*]\nword = \u00e9\nIndent = 3\n[a.cs]\nindent = 4\ngenerated_code = true");
        folder.Write(".globalconfig", "is_global = true\nbuild_property.RootNamespace = App\nindent = 5");
        var arguments = folder.Arguments([.. options, "/analyzer:Generator.dll", "/additionalfile:note.txt", "/analyzerconfig:.editorconfig", "/analyzerconfig:.globalconfig", "a.cs"]);

        var generated = _generators.Run(folder.Load(arguments));

        folder.AssertAsTheCompiler(arguments, TestFolder.Emit(generated));
        Assert.Contains("word=\u00e9", Assert.Single(generated.Generated).ToString(), StringComparison.Ordinal);

        void Write(string name, string text)
        {
            var its = Encoding.GetEncoding(encoding);
            File.WriteAllBytes(Path.Combine(folder.Root, name), [.. isMarked ? its.GetPreamble() : [], .. its.GetBytes(text)]);
        }
    }

    // The C# compiler reads it in a code page of the machine. It is one of several files, which are read at the same time.
    [Theory]
    [InlineData("b.cs")]
    [InlineData("note.txt")]
    public void AFileInAnotherEncodingIsLeftToABuild(string name)
    {
        using var folder = new TestFolder();
        folder.WriteLibrary("Generator.dll", TellingGenerator);
        foreach (var one in new[] { "a.cs", "b.cs", "c.cs", "note.txt" }) folder.Write(one, "// text");
        File.WriteAllBytes(Path.Combine(folder.Root, name), [(byte)'/', (byte)'/', 0xe9]);
        var arguments = folder.Arguments("/analyzer:Generator.dll", "/additionalfile:note.txt", "a.cs", "b.cs", "c.cs");

        var (ok, output) = folder.Compile(arguments);
        Assert.True(ok, output);
        Assert.Contains(name, Assert.Throws<BuildNeededException>(() => folder.Load(arguments)).Message, StringComparison.Ordinal);
    }

    // The C# compiler compares without regard to case everywhere.
    [Theory]
    [InlineData("b/../a.cs")]
    [InlineData("A.cs")]
    public void ASourceListedTwiceIsLeftToABuild(string again)
    {
        using var folder = new TestFolder();
        folder.Write("a.cs", Source);
        // Another file where names that differ in case are two: the C# compiler takes only the first there too.
        if (!File.Exists(Path.Combine(folder.Root, again))) folder.Write(Path.GetFileName(again), Source);
        var arguments = folder.Arguments("a.cs", again);

        var (ok, output) = folder.Compile(arguments);
        Assert.True(ok, output);
        Assert.Contains("CS2002", output, StringComparison.Ordinal);
        Assert.Throws<BuildNeededException>(() => folder.Load(arguments));
    }

    // It could be a link, or the same path in another spelling. No edit may get lost.
    [Fact]
    public void AnEditOfAPathThatTheBuildDoesNotNameIsLeftToABuild()
    {
        using var folder = new TestFolder();
        var known = folder.Write("a.cs", Source);
        var project = folder.Load(folder.Arguments("a.cs"));
        var replacer = new SourceReplacer(_texts);

        foreach (var unknown in new[] { Path.Combine(folder.Root, "b", "..", "a.cs"), Path.Combine(folder.Root, "A.cs"), "a.cs" })
        {
            Assert.Contains(unknown, Assert.Throws<BuildNeededException>(() => replacer.Replace(project, new HashSet<string> { unknown })).Message, StringComparison.Ordinal);
            Assert.Contains(unknown, Assert.Throws<BuildNeededException>(() => replacer.Replace(project, new HashSet<string> { known, unknown })).Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AnErrorGivesNoAssembly()
    {
        using var folder = new TestFolder();
        folder.Write("a.cs", "class C { int M() => \"\"; }");

        var emitted = TestFolder.Emit(_generators.Run(folder.Load(folder.Arguments("a.cs"))));

        Assert.False(folder.Compile(folder.Arguments("a.cs")).Ok);

        Assert.Empty(emitted.Assembly);
        Assert.Empty(emitted.Symbols);
        Assert.Equal("CS0029", Assert.Single(emitted.Diagnostics, static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Id);
    }
}
