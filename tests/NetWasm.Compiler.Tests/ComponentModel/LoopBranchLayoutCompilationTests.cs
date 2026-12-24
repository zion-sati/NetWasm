// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.ComponentModel;

// O3 lays out the final module's loops (WasmLoopBranchLayout): their exits become if arms and their back-edge tests
// move into both arms of their last if. The loops here take each shape, and the program computes what desktop computes.
public sealed class LoopBranchLayoutCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class Loops
        {
            // A found exit that leaves with a value, and an if/else that ends the body before the loop's test.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Search(int[] values, int key)
            {
                int low = 0, high = values.Length - 1;
                while (low <= high)
                {
                    var middle = (int)((uint)(low + high) >> 1);
                    var value = values[middle];
                    if (value == key) return middle;
                    if (value < key) low = middle + 1;
                    else high = middle - 1;
                }
                return ~low;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Steps(long n, int limit)
            {
                var steps = 0;
                do
                {
                    if ((n & 1) == 0) n >>= 1;
                    else n = 3 * n + 1;
                    steps++;
                }
                while (n != 1 && steps < limit);
                return steps;
            }

            // The inner loop leaves to the outer loop's next iteration and the outer loop leaves with a value.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static long Pair(int[] values, int target)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    for (var j = i + 1; j < values.Length; j++)
                    {
                        if (values[i] + values[j] == target) return (long)i << 32 | (uint)j;
                        if (values[j] > target) goto next;
                    }
                next:;
                }
                return -1;
            }

            // An exit that carries a double.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static double Root(double x)
            {
                var guess = x / 2;
                for (var i = 0; i < 64; i++)
                {
                    var next = (guess + x / guess) / 2;
                    if (Math.Abs(next - guess) < 1e-12) return next;
                    guess = next;
                }
                return guess;
            }

            // A loop around a try whose handler leaves it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Parse(string[] texts)
            {
                var total = 0;
                foreach (var text in texts)
                {
                    try
                    {
                        total += int.Parse(text);
                    }
                    catch (FormatException)
                    {
                        if (total > 100) break;
                        total -= 1;
                    }
                }
                return total;
            }

            public static string Run()
            {
                var values = new int[257];
                for (var i = 0; i < values.Length; i++) values[i] = i * 3 + (i & 7);
                Array.Sort(values);
                var text = new System.Text.StringBuilder();
                foreach (var key in new[] { -1, 0, 3, 100, 384, 770, 771, 900 })
                    text.Append(Search(values, key)).Append(',').Append(values.AsSpan().BinarySearch(key)).Append(';');
                foreach (var n in new long[] { 1, 2, 7, 27, 97, 871 }) text.Append(Steps(n, 1000)).Append(';');
                text.Append(Pair(values, 400)).Append(';').Append(Pair(values, 5)).Append(';').Append(Pair(values, -3));
                foreach (var x in new[] { 2.0, 10.0, 1e6 }) text.Append(';').Append(Root(x).ToString("R"));
                text.Append(';').Append(Parse(["1", "x", "40", "y", "70", "z", "5", "w"]));
                text.Append(';').Append("haystack with needles".IndexOf("needle", StringComparison.Ordinal));
                text.Append(';').Append(values.AsSpan().IndexOf(771));
                return text.ToString();
            }

            public static int Check(int input) => Run().Length + input;
        }

        public static class Program
        {
            public static int Main()
            {
                Console.WriteLine(Loops.Run());
                return 0;
            }
        }
        """;

    [Fact]
    public async Task LaidOutLoopsComputeWhatDesktopComputes()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler("LoopBranchLayout", Source, TestAssets.RepositorySdkVersion,
            "latest", optimize: true);
        var compiled = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "Program", "Main", [], WasmTarget.Wasm32,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0",
            EntryMethodToken: MainToken(assembly),
            EntryPointKind: CompilerEntryPointKind.ManagedExecutable,
            Optimization: FinalWasmOptimization.O3));
        var application = Path.Combine(assets.Directory, "application.wasm");
        var runtime = Path.Combine(assets.Directory, "runtime.wasm");
        var component = Path.Combine(assets.Directory, "loops.component.wasm");
        File.WriteAllBytes(application, compiled.ApplicationModule);
        await BuildRuntime(assets, compiled, runtime);
        var counts = new List<WasmLoopBranchLayoutCounts>();
        using var services = Services(counts);
        var toolchainWit = Path.Combine(assets.Root, "src", "NetWasm.Toolchain", "wit");
        var world = services.GetRequiredService<IWitWorldSelector>().SelectWorld(services.GetRequiredService<IWitDocumentReader>().Read(toolchainWit), "netwasm:command/command@1.0.0");
        services.GetRequiredService<IComponentPackager>().Package(new(
            application, toolchainWit, services.GetRequiredService<IWitWorldSpecifierFormatter>().Format(world), component,
            ComponentTarget.Wasm32Wasi02, runtime,
            new(ManagedExecutableParameterShape.None, ManagedExecutableReturnShape.ExitCode,
                ManagedExecutableCompletionShape.Synchronous),
            FinalWasmOptimization.O3));

        var (exitCode, output) = await RunWasmtime(assets.Root, "run", component);

        Assert.True(exitCode == 0, output);
        Assert.Equal(Desktop(), output.TrimEnd('\n'));
        var laidOut = Assert.Single(counts);
        Assert.True(
            laidOut.Exits > 0 && laidOut.ValueExits > 0 && laidOut.CopiedTests > 0 && laidOut.TrapExits > 0,
            laidOut.ToString());
    }

    // A Debug link at O3 lays out its loops before the debug sections are written, so its DWARF maps the laid-out
    // code to the loops' lines and its name section still names each function.
    [Fact]
    public async Task ADebugLinkMapsTheLaidOutCodeToItsLinesAndNames()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithPortablePdb("LoopBranchLayoutDebug", Source, optimize: true);
        var compiled = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "Loops", "Check", [],
            Optimization: FinalWasmOptimization.O3, EmitStackTrace: true, ProjectDirectory: assets.Directory));
        var application = Path.Combine(assets.Directory, "application.wasm");
        var symbols = Path.Combine(assets.Directory, "application.wasm.method-symbols");
        var runtime = Path.Combine(assets.Directory, "runtime.wasm");
        var linked = Path.Combine(assets.Directory, "linked.wasm");
        File.WriteAllBytes(application, compiled.ApplicationModule);
        File.WriteAllBytes(symbols, compiled.MethodSymbols!.Bytes);
        await BuildRuntime(assets, compiled, runtime);
        var counts = new List<WasmLoopBranchLayoutCounts>();
        using var services = Services(counts);

        services.GetRequiredService<IRawModuleLinker>().Link(
            new(application, runtime, linked, ComponentTarget.Wasm32Wasi02, FinalWasmOptimization.O3)
            {
                DebugInformation = new WasmDebugInformation(symbols, assets.Directory),
            });

        Assert.True(Assert.Single(counts).Changed > 0, counts[0].ToString());
        var dwarfdump = Path.Combine(Environment.GetEnvironmentVariable("NETWASM_EMSDK_ROOT")!, "upstream", "bin",
            "llvm-dwarfdump");
        var verify = await RunTool(dwarfdump, "--verify", linked);
        Assert.True(verify.ExitCode == 0, verify.Output);
        var lineTable = (await RunTool(dwarfdump, "--debug-line", linked)).Output;
        Assert.Contains("name: \"LoopBranchLayoutDebug.cs\"", lineTable, StringComparison.Ordinal);
        var lines = lineTable.Split('\n')
            .Select(line => System.Text.RegularExpressions.Regex.Match(line, @"^0x[0-9a-f]+\s+(\d+)\s+\d+\s+\d+\s"))
            .Where(match => match.Success)
            .Select(match => int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToHashSet();
        // Search's loop test, its found exit and its two arms.
        var searchLines = Source.Split('\n').Select((text, index) => (Text: text.Trim(), Line: index + 1))
            .Where(line => line.Text is "while (low <= high)" or "if (value == key) return middle;"
                or "if (value < key) low = middle + 1;" or "else high = middle - 1;")
            .Select(line => line.Line)
            .ToArray();
        Assert.Equal(4, searchLines.Length);
        Assert.True(searchLines.Intersect(lines).Count() >= 3, lineTable);
        var printed = (await RunTool("wasm-tools", "print", linked)).Output;
        Assert.Contains("(func $Loops.Search ", printed, StringComparison.Ordinal);
        Assert.Contains("(func $Loops.Steps ", printed, StringComparison.Ordinal);
    }

    private static ServiceProvider Services(List<WasmLoopBranchLayoutCounts> counts) =>
        new ServiceCollection()
            .AddNetWasmCompiler()
            .AddSingleton<IWasmCoreModuleLoopBranchLayoutEditor>(provider => new RecordingLayout(
                new WasmCoreModuleLoopBranchLayoutEditor(provider.GetRequiredService<IByteFileReader>(),
                    provider.GetRequiredService<IByteFileWriter>(), provider.GetRequiredService<IWasmLoopBranchLayout>()),
                counts))
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

    // The same source, as desktop runs it.
    private static string Desktop()
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("LoopBranchLayout.Desktop", [CSharpSyntaxTree.ParseText(Source)],
            references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release));
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        stream.Position = 0;
        var context = new AssemblyLoadContext("LoopBranchLayout.Desktop", isCollectible: true);
        try
        {
            return (string)context.LoadFromStream(stream).GetType("Loops")!.GetMethod("Run")!.Invoke(null, [])!;
        }
        finally
        {
            context.Unload();
        }
    }

    private static async Task BuildRuntime(TestAssets assets, CompilationResult compiled, string runtime)
    {
        var layout = Path.Combine(assets.Directory, "runtime-layout.json");
        RuntimeLayoutFiles.Write(layout, compiled);
        var built = await RunTool(TestBash.Executable, Path.Combine(assets.Root, "eng", "build-netwasm-runtime.sh"),
            "--runtime-layout", layout, "--output", runtime, "--target", "wasm32", "--configuration", "release");
        Assert.True(built.ExitCode == 0, built.Output);
    }

    private static int MainToken(string assembly)
    {
        using var portableExecutable = new PEReader(File.OpenRead(assembly));
        var metadata = portableExecutable.GetMetadataReader();
        return MetadataTokens.GetToken(metadata.MethodDefinitions.Single(handle =>
            metadata.GetString(metadata.GetMethodDefinition(handle).Name) == "Main"));
    }

    private static Task<(int ExitCode, string Output)> RunWasmtime(string workingDirectory, params string[] arguments) =>
        RunTool("wasmtime", arguments, workingDirectory);

    private static Task<(int ExitCode, string Output)> RunTool(string executable, params string[] arguments) =>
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

    private sealed class RecordingLayout(IWasmCoreModuleLoopBranchLayoutEditor inner, List<WasmLoopBranchLayoutCounts> counts)
        : IWasmCoreModuleLoopBranchLayoutEditor
    {
        public WasmLoopBranchLayoutCounts LayOut(string inputPath, string outputPath)
        {
            var laidOut = inner.LayOut(inputPath, outputPath);
            counts.Add(laidOut);
            return laidOut;
        }
    }
}
