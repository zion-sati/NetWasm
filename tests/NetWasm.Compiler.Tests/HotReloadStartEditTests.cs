// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// What a program does before its Main is past once it runs. An edit that needs more of it starts the program again and says
// so; one that only uses for the first time what a program may load as it starts is taken.
public sealed class HotReloadStartEditTests
{
    private const string Program = "HotReloadStarts";
    private const string Main = "public static int Main() { Edit(); return 0; }";

    [Theory]
    [InlineData("public static void Main() => Edit();", "", "the program has another entry point")]
    [InlineData("public static int Main(string[] args) { Edit(); return args.Length; }", "", "the program has another entry point")]
    [InlineData("public static async System.Threading.Tasks.Task Main() { Edit(); await System.Threading.Tasks.Task.Yield(); }", "", "the program has another entry point")]
    [InlineData(Main, "[System.Runtime.CompilerServices.ModuleInitializer] internal static void First() => System.Console.Write('m');",
        Program + " changed a type or member it had, an attribute, a reference, a resource or its first module initializer")]
    [InlineData(Main, "private static int Local() => System.DateTime.Now.Hour;", "the edit changes the module's imports (cm32p2|wasi:")]
    public void AnEditOfItStartsTheProgramAgain(string main, string added, string reason)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, Source(Main, "", ""), names: true, traces: true);

        var edit = Compile(assets, memory, Source(main, added, added.Contains("Local", StringComparison.Ordinal) ? "Local();" : ""), names: true, traces: true);

        Assert.Null(edit.Patch);
        Assert.StartsWith(reason, edit.RestartReason, StringComparison.Ordinal);
    }

    // Its initializer would run before the library's first use. The program has one of its own, so the function that runs them is there.
    [Fact]
    public void TheFirstUseOfALibraryWithAModuleInitializerStartsTheProgramAgain()
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var library = assets.CompileSource("HotReloadStartLibrary", """
            public static class Library
            {
                [System.Runtime.CompilerServices.ModuleInitializer] internal static void First() => Went = 2;
                public static int Went = 1;
            }
            """);
        const string Uses = "[System.Runtime.CompilerServices.ModuleInitializer] internal static void Own() => System.Console.Write('o'); private static int Use() => Library.Went;";
        Compile(assets, memory, Source(Main, Uses, ""), names: true, traces: true, library);

        var edit = Compile(assets, memory, Source(Main, Uses, "System.Console.Write(Use());"), names: true, traces: true, library);

        Assert.Null(edit.Patch);
        Assert.Equal("the edit changes how the program starts: the form of its Main, or its module initializers", edit.RestartReason);
    }

    [Theory]
    [InlineData("System.Console.Write(typeof(EntryPoint).Name);")]
    [InlineData("throw new System.InvalidOperationException();")]
    [InlineData("try { System.Console.Write(int.Parse(\"x\")); } catch (System.FormatException caught) { System.Console.Write(caught.StackTrace); }")]
    public void TheFirstNameOrExceptionIsTaken(string uses)
    {
        foreach (var (names, traces) in new[] { (true, true), (false, false) })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            Compile(assets, memory, Source(Main, "", ""), names, traces);

            var edit = Compile(assets, memory, Source(Main, "", uses), names, traces);

            Assert.Null(edit.RestartReason);
            Assert.NotNull(edit.Patch);
        }
    }

    private static string Source(string main, string added, string uses) => $$"""
        public static class EntryPoint
        {
            private static void Edit() { System.Console.Write(System.DateTime.UtcNow.Hour); {{uses}} }
            {{added}}
            {{main}}
        }
        """;

    private static ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, string source, bool names, bool traces,
        params string[] libraries)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(new(assets.CompileSourceWithPortablePdb(Program, source, references: libraries), [assets.CoreLib, .. libraries],
            "EntryPoint", "Main", [], Optimization: FinalWasmOptimization.O0, EmitTypeNames: names, EmitStackTrace: traces,
            EntryPointKind: CompilerEntryPointKind.ManagedExecutable,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"), WitWorld: "netwasm:platform/platform@1.0.0")
        { HotReloadAssemblies = [Program], IntermediateOutputPath = Program, CompiledUnits = true });
    }
}
