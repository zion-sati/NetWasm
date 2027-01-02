// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Tests.Compilation;

/// <summary>What a project was loaded from changes while the process runs: its generators, analyzers, references and configuration.</summary>
public sealed class ChangedInputTests : IDisposable
{
    private readonly TestFolder _folder = new();
    private readonly string[] _arguments;

    public ChangedInputTests()
    {
        WriteReference("one");
        WriteLibrary("one");
        WriteGenerator("one");
        _folder.Write("note.txt", "one");
        _folder.Write(".globalconfig", "is_global = true\nvalue = one");
        _folder.Write("a.cs", "class C { string M() => Reference.Value + All.Value; }");
        _arguments = _folder.Arguments("/analyzer:tools/Generator.dll", "/analyzer:tools/Library.dll", "/reference:Reference.dll", "/additionalfile:note.txt", "/analyzerconfig:.globalconfig", "a.cs");
    }

    public void Dispose() => _folder.Dispose();

    // Always the same names and versions, and other content.
    private void WriteReference(string value) => _folder.WriteLibrary("Reference.dll", $"public static class Reference {{ public const string Value = \"{value}\"; }}");

    private void WriteLibrary(string value) => _folder.WriteLibrary("tools/Library.dll", $"public static class Library {{ public static string Value => \"{value}\"; }}");

    // Its file has whatever a build can change.
    private void WriteGenerator(string value) => _folder.WriteLibrary("tools/Generator.dll", """
        using System.Linq; using Microsoft.CodeAnalysis;
        [Generator] public sealed class G : IIncrementalGenerator
        {
            public void Initialize(IncrementalGeneratorInitializationContext context)
            {
                var texts = context.AdditionalTextsProvider.Select(static (file, _) => file.GetText().ToString()).Collect();
                var values = context.AnalyzerConfigOptionsProvider.Select(static (options, _) => options.GlobalOptions.TryGetValue("value", out var value) ? value : "");
                context.RegisterSourceOutput(texts.Combine(values), static (output, all) =>
                    output.AddSource("all.cs", "class All { public const string Value = \"OWN " + Library.Value + " " + all.Left.Single() + " " + all.Right + "\"; }"));
            }
        }
        """.Replace("OWN", value, StringComparison.Ordinal), references: Path.Combine(_folder.Root, "tools", "Library.dll"));

    private LoadedProject Load() => _folder.Load(_arguments);

    private static EmittedAssembly Emit(LoadedProject project) => TestFolder.Emit(new GeneratorRunner().Run(project));

    private void AssertAsTheCompiler(EmittedAssembly emitted) => _folder.AssertAsTheCompiler(_arguments, emitted);

    // A build may write each of them while this process has it loaded.
    [Fact]
    public void FilesCanBeWrittenOverAndDeletedWhileTheyAreLoaded()
    {
        string[] files = [Path.Combine(_folder.Root, "tools", "Generator.dll"), Path.Combine(_folder.Root, "tools", "Library.dll"), Path.Combine(_folder.Root, "Reference.dll")];
        var project = Load();
        var first = Emit(project);
        AssertAsTheCompiler(first);

        foreach (var file in files)
        {
            // In place, as a copy does, and not as a new file of that name.
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.None);
            stream.Write(new byte[stream.Length]);
        }
        Assert.Equal(first.Assembly, Emit(project).Assembly);
        foreach (var file in files) File.Delete(file);
        Assert.Equal(first.Assembly, Emit(project).Assembly);
    }

    [Theory]
    [InlineData("generator")]
    [InlineData("library")]
    [InlineData("reference")]
    [InlineData("configuration")]
    [InlineData("additional file")]
    public void AProjectThatIsLoadedAgainHasTheChange(string changed)
    {
        var project = Load();
        var first = Emit(project);
        switch (changed)
        {
            case "generator": WriteGenerator("two"); break;
            case "library": WriteLibrary("two"); break;
            case "reference": WriteReference("two"); break;
            case "configuration": _folder.Write(".globalconfig", "is_global = true\nvalue = two"); break;
            default: _folder.Write("note.txt", "two"); break;
        }

        var second = Emit(Load());

        AssertAsTheCompiler(second);
        Assert.NotEqual(first.Assembly, second.Assembly);
        // The one that was loaded before does not change under an edit.
        Assert.Equal(first.Assembly, Emit(project).Assembly);
    }
}
