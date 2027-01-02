// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Tests;

/// <summary>A project's folder for one test, with the C# compiler's own program to compare with.</summary>
internal sealed class TestFolder : IDisposable
{
    public static string CompilerFolder { get; } = typeof(TestFolder).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(static data => data.Key == "CompilerFolder").Value!;
    private static readonly string Csc = Path.Combine(CompilerFolder, "csc.dll");

    private static readonly SourceTextReader Texts = new();

    public string Root { get; } = WithoutLinks(Directory.CreateTempSubdirectory("netwasm-fast-edits-").FullName);

    // The assemblies of the .NET that runs the tests.
    public static IReadOnlyList<string> References { get; } =
        [.. new[] { "System.Private.CoreLib", "System.Runtime", "System.Collections", "System.Console", "System.Linq" }.Select(static name => Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), name + ".dll"))];

    public static IReadOnlyList<string> SdkAnalyzers { get; } =
        [.. new[] { "analyzers", "codestyle/cs" }.SelectMany(static name => Directory.EnumerateFiles(Path.GetFullPath(Path.Combine(CompilerFolder, "../../Sdks/Microsoft.NET.Sdk", name)), "*.dll"))];

    // The C# compiler's own program asks the system for its folder, which answers without links, and writes that into the symbols.
    // The temporary folder of macOS is behind one.
    private static string WithoutLinks(string folder)
    {
        if (Path.GetDirectoryName(folder) is not { } parent) return folder;
        var path = Path.Combine(WithoutLinks(parent), Path.GetFileName(folder));
        return Directory.ResolveLinkTarget(path, returnFinalTarget: true)?.FullName ?? path;
    }

    public string Write(string name, string text)
    {
        var path = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    // As a build gives them: one argument an item, with a command line's quotes.
    public string[] Arguments(params string[] more) =>
        ["/noconfig", "/nostdlib+", "/deterministic+", "/debug:portable", "/checksumalgorithm:SHA256", "/target:library", $"/out:\"{Path.Combine(Root, "out", "App.dll")}\"",
            .. References.Select(static file => $"/reference:\"{file}\""), .. more];

    // What the C# compiler prints, and whether it succeeded. Its output is in the folder "out".
    public (bool Ok, string Output) Compile(params string[] arguments) => CompileIn(Root, arguments);

    public (bool Ok, string Output) CompileIn(string folder, string[] arguments)
    {
        Directory.CreateDirectory(Path.Combine(Root, "out"));
        // It does not take this one from a file.
        var response = Write("csc.rsp", string.Join('\n', arguments.Where(static argument => argument != "/noconfig").Select(static argument => argument.Contains(' ', StringComparison.Ordinal) && !argument.Contains('"', StringComparison.Ordinal) ? $"\"{argument}\"" : argument)));
        using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath is { } path && Path.GetFileNameWithoutExtension(path) == "dotnet" ? path : "dotnet",
            // On the .NET that runs the tests, since its version goes into the symbols.
            ["exec", "--fx-version", Path.GetFileName(Path.TrimEndingDirectorySeparator(RuntimeEnvironment.GetRuntimeDirectory())), Csc, "/noconfig", "/nologo", "@" + response])
        { WorkingDirectory = folder, RedirectStandardOutput = true })!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode == 0, output);
    }

    // The same arguments, in this process.
    public LoadedProject Load(params string[] arguments) =>
        new ProjectLoader(new CompilerArgumentReader(), Texts, new AnalyzerReader(static files => new AnalyzerAssemblyLoader(CompilerFolder, new AnalyzerFileFinder(files)))).Load(arguments, Root);

    public static EmittedAssembly Emit(GeneratedProject project) => new AssemblyEmitter(new Win32ResourceFactory(), Texts).Emit(project, TestContext.Current.CancellationToken);

    // The C# compiler's own program is asked, and has to write the same bytes. What it prints is the result.
    public string AssertAsTheCompiler(string[] arguments, EmittedAssembly emitted)
    {
        var (ok, output) = Compile(arguments);
        Assert.True(ok, output);
        Assert.Equal(Output("App.dll"), emitted.Assembly.AsSpan());
        Assert.Equal(Output("App.pdb"), emitted.Symbols.AsSpan());
        return output;
    }

    public byte[] Output(string name) => File.ReadAllBytes(Path.Combine(Root, "out", name));

    // A library of the project's own, as a generator or an analyzer needs one.
    public string WriteLibrary(string path, string source, string version = "1.0.0.0", params string[] references)
    {
        var file = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var compilation = CSharpCompilation.Create(Path.GetFileNameWithoutExtension(file),
            [CSharpSyntaxTree.ParseText(source), CSharpSyntaxTree.ParseText($"[assembly: System.Reflection.AssemblyVersion(\"{version}\")]")],
            [.. AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!.ToString()!.Split(Path.PathSeparator).Concat(references).Select(static path => MetadataReference.CreateFromFile(path))],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var result = compilation.Emit(file);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics));
        return file;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
