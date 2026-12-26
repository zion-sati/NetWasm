// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.ComponentModel;

// What the tests of the final module's edits share: the runtime module, the tools they run, and desktop's answer.
internal static class FinalModules
{
    // What a type's Run of the source returns on desktop.
    public static string Desktop(string source, string type)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(type + ".Desktop", [CSharpSyntaxTree.ParseText(source)],
            references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release));
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        stream.Position = 0;
        var context = new AssemblyLoadContext(type + ".Desktop", isCollectible: true);
        try
        {
            return (string)context.LoadFromStream(stream).GetType(type)!.GetMethod("Run")!.Invoke(null, [])!;
        }
        finally
        {
            context.Unload();
        }
    }

    public static async Task BuildRuntime(TestAssets assets, CompilationResult compiled, string runtime)
    {
        var layout = Path.Combine(assets.Directory, "runtime-layout.json");
        RuntimeLayoutFiles.Write(layout, compiled);
        var built = await RunTool(TestBash.Executable, Path.Combine(assets.Root, "eng", "build-netwasm-runtime.sh"),
            "--runtime-layout", layout, "--output", runtime, "--target", "wasm32", "--configuration", "release");
        Assert.True(built.ExitCode == 0, built.Output);
    }

    public static int MainToken(string assembly)
    {
        using var portableExecutable = new PEReader(File.OpenRead(assembly));
        var metadata = portableExecutable.GetMetadataReader();
        return MetadataTokens.GetToken(metadata.MethodDefinitions.Single(handle =>
            metadata.GetString(metadata.GetMethodDefinition(handle).Name) == "Main"));
    }

    public static Task<(int ExitCode, string Output)> RunWasmtime(string workingDirectory, params string[] arguments) =>
        RunTool("wasmtime", arguments, workingDirectory);

    public static Task<(int ExitCode, string Output)> RunTool(string executable, params string[] arguments) =>
        RunTool(executable, arguments, null);

    private static async Task<(int ExitCode, string Output)> RunTool(
        string executable, string[] arguments, string? workingDirectory)
    {
        var start = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        if (workingDirectory is not null) start.WorkingDirectory = workingDirectory;
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{executable} did not start.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await ProcessExits.WithinLimit(process, executable + " " + string.Join(' ', arguments));
        return (process.ExitCode, await output + await error);
    }
}
