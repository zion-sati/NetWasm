// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.ComponentModel;

// Os and Oz split the checks that wasm-opt joined into one branch to a throw (WasmTrapBranchSplitter). The arrays here
// have two and three dimensions, each index goes out of range by itself and with the others, and the program computes
// what desktop computes, the stores before a throw included.
public sealed class TrapBranchSplitCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Text;

        public static class Checks
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static double Inner(double[,] a, double[,] b, int row, int column)
            {
                var sum = 0.0;
                for (var i = 0; i < 5; i++)
                    sum += a[row, i] * b[i, column];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Middle(int[,] a, int last)
            {
                var sum = 0;
                for (var row = 0; row <= last; row++)
                    sum += Math.Max(Math.Min(a[row, 1], a[row, 2]), a[row, 3]);
                return sum;
            }

            // The store happens for every element before the one out of range.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Fill(int[,,] a, int x, int y, int z)
            {
                for (var i = 0; i <= z; i++)
                    a[x, y, i] = i + 1;
            }

            private static string Try(Func<string> run)
            {
                try { return run(); }
                catch (IndexOutOfRangeException) { return "range"; }
                finally { _finished++; }
            }

            private static int _finished;

            public static string Run()
            {
                var text = new StringBuilder();
                var a = new double[5, 5]; var b = new double[5, 4]; var short5 = new double[4, 5];
                for (var i = 0; i < 5; i++) for (var j = 0; j < 4; j++) { a[i, j] = i * 3 + j; b[i, j] = i - j * 2; }
                foreach (var (row, column) in new[] { (0, 0), (4, 3), (5, 0), (-1, 0), (0, 4), (0, -1), (int.MaxValue, int.MinValue) })
                    text.Append(Try(() => Inner(a, b, row, column).ToString())).Append(';');
                text.Append(Try(() => Inner(short5, a, 3, 0).ToString())).Append(Try(() => Inner(a, short5, 3, 0).ToString())).Append(';');
                var wide = new int[6, 4]; var narrow = new int[6, 3];
                for (var i = 0; i < 6; i++) for (var j = 0; j < 3; j++) { wide[i, j] = i * j; narrow[i, j] = i + j; }
                foreach (var last in new[] { 0, 5, 6 }) text.Append(Try(() => Middle(wide, last).ToString())).Append(Try(() => Middle(narrow, last).ToString())).Append(';');
                var cube = new int[2, 3, 4];
                foreach (var (x, y, z) in new[] { (0, 0, 3), (1, 2, 4), (2, 0, 0), (0, 3, 1), (-1, -1, -1), (1, 1, -1), (0, -3, 2) })
                {
                    text.Append(Try(() => { Fill(cube, x, y, z); return "filled"; }));
                    foreach (var value in cube) text.Append(value);
                    text.Append(';');
                }
                return text.Append(_finished).ToString();
            }

            public static int Check(int input) => Run().Length + input;
        }

        public static class Program
        {
            public static int Main()
            {
                Console.WriteLine(Checks.Run());
                return 0;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public async Task SplitChecksComputeWhatDesktopComputes(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler("TrapBranchSplit", Source, TestAssets.RepositorySdkVersion,
            "latest", optimize: true);
        var compiled = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "Program", "Main", [], WasmTarget.Wasm32,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0",
            EntryMethodToken: FinalModules.MainToken(assembly),
            EntryPointKind: CompilerEntryPointKind.ManagedExecutable,
            Optimization: optimization));
        var application = Path.Combine(assets.Directory, "application.wasm");
        var runtime = Path.Combine(assets.Directory, "runtime.wasm");
        var component = Path.Combine(assets.Directory, "checks.component.wasm");
        File.WriteAllBytes(application, compiled.ApplicationModule);
        await FinalModules.BuildRuntime(assets, compiled, runtime);
        var splits = new List<int>();
        using var services = Services(splits);
        var toolchainWit = Path.Combine(assets.Root, "src", "NetWasm.Toolchain", "wit");
        var world = services.GetRequiredService<IWitWorldSelector>().SelectWorld(services.GetRequiredService<IWitDocumentReader>().Read(toolchainWit), "netwasm:command/command@1.0.0");
        services.GetRequiredService<IComponentPackager>().Package(new(
            application, toolchainWit, services.GetRequiredService<IWitWorldSpecifierFormatter>().Format(world), component,
            ComponentTarget.Wasm32Wasi02, runtime,
            new(ManagedExecutableParameterShape.None, ManagedExecutableReturnShape.ExitCode,
                ManagedExecutableCompletionShape.Synchronous),
            optimization));

        var (exitCode, output) = await FinalModules.RunWasmtime(assets.Root, "run", component);

        Assert.True(exitCode == 0, output);
        Assert.Equal(FinalModules.Desktop(Source, "Checks"), output.TrimEnd('\n'));
        Assert.True(Assert.Single(splits) > 0);
    }

    // A Debug link splits the checks before the debug sections are written, so its DWARF maps the split code to its lines
    // and its name section still names each function.
    [Theory]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public async Task ADebugLinkMapsTheSplitCodeToItsLinesAndNames(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithPortablePdb("TrapBranchSplitDebug", Source, optimize: true);
        var compiled = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "Checks", "Check", [],
            Optimization: optimization, EmitStackTrace: true, ProjectDirectory: assets.Directory));
        var application = Path.Combine(assets.Directory, "application.wasm");
        var symbols = Path.Combine(assets.Directory, "application.wasm.method-symbols");
        var runtime = Path.Combine(assets.Directory, "runtime.wasm");
        var linked = Path.Combine(assets.Directory, "linked.wasm");
        File.WriteAllBytes(application, compiled.ApplicationModule);
        File.WriteAllBytes(symbols, compiled.MethodSymbols!.Bytes);
        await FinalModules.BuildRuntime(assets, compiled, runtime);
        var splits = new List<int>();
        using var services = Services(splits);

        services.GetRequiredService<IRawModuleLinker>().Link(
            new(application, runtime, linked, ComponentTarget.Wasm32Wasi02, optimization)
            {
                DebugInformation = new WasmDebugInformation(symbols, assets.Directory),
            });

        Assert.True(Assert.Single(splits) > 0);
        var dwarfdump = Path.Combine(Environment.GetEnvironmentVariable("NETWASM_EMSDK_ROOT")!, "upstream", "bin",
            "llvm-dwarfdump");
        var verify = await FinalModules.RunTool(dwarfdump, "--verify", linked);
        Assert.True(verify.ExitCode == 0, verify.Output);
        var lineTable = (await FinalModules.RunTool(dwarfdump, "--debug-line", linked)).Output;
        Assert.Contains("name: \"TrapBranchSplitDebug.cs\"", lineTable, StringComparison.Ordinal);
        var lines = lineTable.Split('\n')
            .Select(line => System.Text.RegularExpressions.Regex.Match(line, @"^0x[0-9a-f]+\s+(\d+)\s+\d+\s+\d+\s"))
            .Where(match => match.Success)
            .Select(match => int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToHashSet();
        var accesses = Source.Split('\n').Select((text, index) => (Text: text.Trim(), Line: index + 1))
            .Where(line => line.Text is "sum += a[row, i] * b[i, column];" or "a[x, y, i] = i + 1;")
            .Select(line => line.Line)
            .ToArray();
        Assert.Equal(2, accesses.Length);
        Assert.True(accesses.All(lines.Contains), lineTable);
        var printed = (await FinalModules.RunTool("wasm-tools", "print", linked)).Output;
        Assert.Contains("(func $Checks.Inner ", printed, StringComparison.Ordinal);
        Assert.Contains("(func $Checks.Fill ", printed, StringComparison.Ordinal);
    }

    private static ServiceProvider Services(List<int> splits) =>
        new ServiceCollection()
            .AddNetWasmCompiler()
            .AddSingleton<IWasmCoreModuleTrapBranchSplitEditor>(provider => new RecordingSplit(
                new WasmCoreModuleTrapBranchSplitEditor(provider.GetRequiredService<IByteFileReader>(),
                    provider.GetRequiredService<IByteFileWriter>(), provider.GetRequiredService<IWasmTrapBranchSplitter>()),
                splits))
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

    private sealed class RecordingSplit(IWasmCoreModuleTrapBranchSplitEditor inner, List<int> splits)
        : IWasmCoreModuleTrapBranchSplitEditor
    {
        public int Split(string inputPath, string outputPath)
        {
            var split = inner.Split(inputPath, outputPath);
            splits.Add(split);
            return split;
        }
    }
}
