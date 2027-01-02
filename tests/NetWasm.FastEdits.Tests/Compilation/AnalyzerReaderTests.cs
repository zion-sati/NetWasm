// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Runtime.InteropServices;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Tests.Compilation;

/// <summary>Which generators and analyzers a project gets, and which libraries they get: always those that the C# compiler's own program gives them.</summary>
public sealed class AnalyzerReaderTests : IDisposable
{
    private const string Library = "public class Shared { }";

    private const string Analyzer = """
        using System.Collections.Immutable; using Microsoft.CodeAnalysis; using Microsoft.CodeAnalysis.Diagnostics;
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class A : DiagnosticAnalyzer
        {
            public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [];
            public override void Initialize(AnalysisContext context) { }
        }
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class S : DiagnosticSuppressor
        {
            public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions => [];
            public override void ReportSuppressions(SuppressionAnalysisContext context) { }
        }
        """;

    private readonly TestFolder _folder = new();

    public AnalyzerReaderTests() => _folder.Write("a.cs", "class C { }");

    public void Dispose() => _folder.Dispose();

    // The name of its file is also that of its class. What it finds out goes into the program.
    private void WriteGenerator(string path, string finds, string library)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        _folder.WriteLibrary(path, $$"""
            using System; using System.Globalization; using System.Runtime.InteropServices; using Microsoft.CodeAnalysis;
            [Generator] public sealed class {{name}} : IIncrementalGenerator
            {
                [DllImport("native")] static extern uint CompressionNative_Crc32(uint value, IntPtr buffer, int length);
                static string Text(string culture)
                {
                    try { return typeof(Shared).Assembly.GetSatelliteAssembly(new CultureInfo(culture)).GetName().CultureName; }
                    catch (Exception exception) { return exception.GetType().Name; }
                }
                public void Initialize(IncrementalGeneratorInitializationContext context) => context.RegisterSourceOutput(context.CompilationProvider,
                    static (output, _) => output.AddSource("{{name}}.cs", "class {{name}} { public const string Found = \"" + {{finds}} + "\"; }"));
            }
            """, references: library);
    }

    // What the generators found, which is what they find in the C# compiler's own program.
    private string[] Found(params string[] options)
    {
        var arguments = _folder.Arguments([.. options, "a.cs"]);
        var generated = new GeneratorRunner().Run(_folder.Load(arguments));
        var printed = _folder.AssertAsTheCompiler(arguments, TestFolder.Emit(generated));
        var failed = generated.Diagnostics.Where(static diagnostic => diagnostic.Id == "CS8785").Select(static diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(printed.Contains("CS8785", StringComparison.Ordinal), failed.Length > 0);
        // Its first line, which has the reason.
        Assert.All(failed, message => Assert.Contains(message.Split('\n')[0].TrimEnd(), printed, StringComparison.Ordinal));
        return [.. generated.Generated.Select(static tree => tree.ToString().Split('"')[1])];
    }

    private const string Version = "typeof(Shared).Assembly.GetName().Version";

    [Fact]
    public void AGeneratorGetsTheLibraryBesideIt()
    {
        string[] options = [];
        foreach (var version in new[] { "1", "2" })
        {
            var library = _folder.WriteLibrary($"{version}/Shared.dll", Library, version + ".0.0.0");
            WriteGenerator($"{version}/Generator{version}.dll", Version, library);
            options = [.. options, $"/analyzer:{version}/Generator{version}.dll", $"/analyzer:{version}/Shared.dll"];
        }

        Assert.Equal(["1.0.0.0", "2.0.0.0"], Found(options));
    }

    // It was compiled with version 2. The build names the others in any order.
    [Theory]
    [InlineData("2.0.0.0", "1", "2", "3")]
    [InlineData("2.0.0.0", "3", "2", "1")]
    [InlineData("3.0.0.0", "3", "1")]
    [InlineData("3.0.0.0", "1", "3")]
    [InlineData("4.0.0.0", "1", "4", "5")]
    public void WithoutOneBesideItItGetsItsVersionOrTheNewest(string expected, params string[] folders)
    {
        // The last one has the file name, and is another assembly.
        foreach (var version in new[] { "1", "2", "3", "4" }) _folder.WriteLibrary($"{version}/Shared.dll", Library, version + ".0.0.0");
        File.Copy(_folder.WriteLibrary("other/Different.dll", Library, "9.0.0.0"), Path.Combine(Directory.CreateDirectory(Path.Combine(_folder.Root, "5")).FullName, "Shared.dll"));
        WriteGenerator("g/Generator.dll", Version, Path.Combine(_folder.Root, "2", "Shared.dll"));

        Assert.Equal([expected], Found(["/analyzer:g/Generator.dll", .. folders.Select(static folder => $"/analyzer:{folder}/Shared.dll")]));
    }

    // This process has a library of that name for itself, and a newer one.
    [Fact]
    public void AGeneratorDoesNotGetALibraryOfThisProcess()
    {
        WriteGenerator("g/Generator.dll", Version, _folder.WriteLibrary("g/Mono.Cecil.dll", Library, "0.5.0.0"));

        Assert.Equal(["0.5.0.0"], Found("/analyzer:g/Generator.dll", "/analyzer:g/Mono.Cecil.dll"));
        Assert.Empty(Found("/analyzer:g/Generator.dll"));
    }

    // Newer than the one of .NET that the compiler has.
    [Fact]
    public void AGeneratorGetsANewerLibraryThanTheCompilers()
    {
        WriteGenerator("g/Generator.dll", Version, _folder.WriteLibrary("g/System.Linq.dll", Library, "99.0.0.0"));

        Assert.Equal(["99.0.0.0"], Found("/analyzer:g/Generator.dll", "/analyzer:g/System.Linq.dll"));
    }

    // Texts of a culture lie beside the library in a folder of its name, or in that of a wider culture.
    [Fact]
    public void ALibraryGetsItsTexts()
    {
        _folder.WriteLibrary("g/de/Shared.resources.dll", "[assembly: System.Reflection.AssemblyCulture(\"de\")]");
        WriteGenerator("g/Generator.dll", "Text(\"de\") + Text(\"de-CH\") + Text(\"fr\")", _folder.WriteLibrary("g/Shared.dll", Library));

        Assert.Equal(["dedeFileNotFoundException"], Found("/analyzer:g/Generator.dll", "/analyzer:g/Shared.dll"));
    }

    // The C# compiler's server, which builds use, finds texts beside a library only in the generator's own folder. Its program
    // finds these when it runs alone.
    [Fact]
    public void ALibraryInAnotherFolderHasNoTexts()
    {
        var files = new AnalyzerFileFinder([_folder.WriteLibrary("l/Shared.dll", Library)]);
        foreach (var folder in new[] { "g", "l" }) _folder.WriteLibrary(folder + "/de/Shared.resources.dll", "[assembly: System.Reflection.AssemblyCulture(\"de\")]");

        Assert.Null(files.Find(new("Shared.resources") { CultureInfo = CultureInfo.GetCultureInfo("de") }, Path.Combine(_folder.Root, "g")));
    }

    [Fact]
    public void AFileThatTheBuildDidNotNameIsNotLoaded()
    {
        WriteGenerator("g/Generator.dll", Version, _folder.WriteLibrary("g/Shared.dll", Library));

        Assert.Empty(Found("/analyzer:g/Generator.dll"));
    }

    // The C# compiler warns of a file that is no assembly, and gives it to a generator that calls it.
    [Fact]
    public void ANativeLibraryIsLeftToABuild()
    {
        WriteGenerator("g/Generator.dll", "CompressionNative_Crc32(7, IntPtr.Zero, 0)", _folder.WriteLibrary("Shared.dll", Library));
        var name = OperatingSystem.IsWindows() ? "System.IO.Compression.Native.dll" : "libSystem.IO.Compression.Native" + (OperatingSystem.IsMacOS() ? ".dylib" : ".so");
        File.Copy(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), name), Path.Combine(_folder.Root, "g", "native.dll"));
        var arguments = _folder.Arguments("/analyzer:g/Generator.dll", "/analyzer:g/native.dll", "a.cs");

        var (ok, output) = _folder.Compile(arguments);
        Assert.True(ok, output);
        Assert.Contains("CS8034", output, StringComparison.Ordinal);
        Assert.DoesNotContain("CS8785", output, StringComparison.Ordinal);
        Assert.Throws<BuildNeededException>(() => _folder.Load(arguments));
    }

    [Fact]
    public void EachAssemblyIsReadOnceAndSuppressorsStayWithoutAnalyzers()
    {
        _folder.WriteLibrary("Analyzer.dll", Analyzer);

        Assert.Equal(["A", "S"], _folder.Load(_folder.Arguments("/analyzer:Analyzer.dll", "/analyzer:Analyzer.dll", "a.cs")).Analyzers.Select(static analyzer => analyzer.GetType().Name).Order());
        Assert.Equal("S", Assert.Single(_folder.Load(_folder.Arguments("/analyzer:Analyzer.dll", "/skipanalyzers+", "a.cs")).Analyzers).GetType().Name);
    }

    [Fact]
    public void ALibraryWithoutAnalyzersIsNoFailure()
    {
        _folder.WriteLibrary("Shared.dll", Library);

        Assert.Empty(Found("/analyzer:Shared.dll"));
        Assert.Empty(_folder.Load(_folder.Arguments("/analyzer:Shared.dll", "a.cs")).Analyzers);
    }

    [Fact]
    public void WhatCannotBeLoadedIsLeftToABuild()
    {
        _folder.Write("Analyzer.dll", "no assembly");

        Assert.StartsWith("A generator or an analyzer cannot be loaded: ",
            Assert.Throws<BuildNeededException>(() => _folder.Load(_folder.Arguments("/analyzer:Analyzer.dll", "a.cs"))).Message, StringComparison.Ordinal);
    }
}
