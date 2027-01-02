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
    // The initializer runs before the library's first code or static field, and not for the name of one of its types.
    [Theory]
    [InlineData("", "Library.Went", true)]
    [InlineData(" = 1", "Library.Went", true)]
    [InlineData("", "Library.Called()", true)]
    [InlineData("", "typeof(Library).Name.Length", false)]
    [InlineData("", "typeof(Named).Name.Length", false)]
    public void TheFirstUseOfALibraryWithAModuleInitializerStartsTheProgramAgain(string value, string use, bool runs)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var library = assets.CompileSource("HotReloadStartLibrary", $$"""
            public static class Library
            {
                [System.Runtime.CompilerServices.ModuleInitializer] internal static void First() => Went = 2;
                public static int Went{{value}};
                public static int Called() => 3;
            }
            public class Named { public override string ToString() => "named"; }
            """);
        var uses = $"[System.Runtime.CompilerServices.ModuleInitializer] internal static void Own() => System.Console.Write('o'); private static int Use() => {use};";
        Compile(assets, memory, Source(Main, uses, ""), names: true, traces: true, library);

        var edit = Compile(assets, memory, Source(Main, uses, "System.Console.Write(Use());"), names: true, traces: true, library);

        Assert.False(edit.PatchedLastCompile);
        Assert.Equal(runs, edit.Patch is null);
        Assert.Equal(runs ? "the edit changes how the program starts: the form of its Main, or its module initializers" : null, edit.RestartReason);
    }

    // It needs nothing of the runtime as it starts, yet it has the function that readies it, as every module has.
    [Fact]
    public void AProgramThatNeedsNoRuntimeTakesAnEdit()
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        ModuleCompilationResult Edited(string members)
        {
            using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
            return services.GetRequiredService<INetWasmModuleCompiler>().Compile(Options(assets, $"public static class EntryPoint {{ {members} }}"));
        }
        Edited("public static int Main() => 0;");

        var edit = Edited("private static int Added() => 1; public static int Main() => Added();");

        Assert.Null(edit.RestartReason);
        Assert.NotNull(edit.Patch);
    }

    // The IL that loads one stays the same, but the loads extend the sign.
    [Fact]
    public void AnEnumStoredInAnotherWayStartsTheProgramAgain()
    {
        static string Stored(string type) => Source(Main, $"private enum Mode : {type} {{ None }} private static readonly Mode[] s_modes = [unchecked((Mode)200)]; private static T First<T>(T[] of) => of[0];",
            "System.Console.Write((int)First(s_modes));");
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, Stored("byte"), names: true, traces: true);

        var edit = Compile(assets, memory, Stored("sbyte"), names: true, traces: true);

        Assert.Null(edit.Patch);
        Assert.StartsWith(Program + " changed a type or member it had", edit.RestartReason, StringComparison.Ordinal);
        Assert.Equal(Compile(assets, new UnitStoreMemory(), Stored("sbyte"), names: true, traces: true).ApplicationModule, edit.ApplicationModule);
    }

    // The page binds the modules a program names when it opens it, so the import of another would fail there.
    [Fact]
    public void OnlyAModuleTheAppLacksStartsTheProgramAgain()
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        CompileImport(assets, memory, "first", "one");

        var text = CompileImport(assets, memory, "first", "two");
        var module = CompileImport(assets, memory, "second", "two");

        Assert.Null(text.RestartReason);
        Assert.NotNull(text.Patch);
        Assert.Equal("the edit imports the module 'second', which the running app does not have", module.RestartReason);
        Assert.Null(module.Patch);
        Assert.Equal("second", Assert.Single(module.InteropManifest.ModuleImports).Module);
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

    // The C# compiler says which strings may be null in an attribute, and so does the page's own declaration of the method.
    [Fact]
    public void AnExportHasTheAnnotationsOfTheEdit()
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();

        Assert.True(Export("string", 1).Parameter);
        Assert.Equal((false, true), Export("string", 2));
        Assert.Equal((true, false), Export("string?", 2));

        (bool Whole, bool Parameter) Export(string type, int result)
        {
            var compiled = CompileReactor(assets, memory, $$"""
                #nullable enable
                using System.Runtime.InteropServices.JavaScript;
                public static class EntryPoint
                {
                    public static int Run(int input) => {{result}};
                    [JSExport("shout")]
                    public static string Shout({{type}} text) => "a";
                }
                """);
            Assert.Null(compiled.RestartReason);
            return (!compiled.PatchedLastCompile, Assert.Single(Assert.Single(compiled.InteropManifest.Exports).NonNullableParameters));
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

    private static ModuleCompilationResult CompileImport(TestAssets assets, UnitStoreMemory memory, string module, string text) => CompileReactor(assets, memory, $$"""
        using System.Runtime.InteropServices.JavaScript;
        using System.Threading.Tasks;
        public static class EntryPoint
        {
            private static string s_text = "";
            public static int Run(int input) => s_text.Length + input;
            [JSExport("load")]
            public static Task Load()
            {
                s_text = "{{text}}";
                return JSHost.ImportAsync("{{module}}", "./module.js");
            }
        }
        """);

    private static ModuleCompilationResult CompileReactor(TestAssets assets, UnitStoreMemory memory, string source)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(CompilerTestSupport.CreateReactorOptions(assets,
            assets.CompileSourceWithPortablePdb(Program, source), "EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            UseJavaScriptExportBoundary = true,
            Optimization = FinalWasmOptimization.O0,
            HotReloadAssemblies = [Program],
            IntermediateOutputPath = Program,
            CompiledUnits = true,
        });
    }

    private static ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, string source, bool names, bool traces,
        params string[] libraries)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(Options(assets, source, libraries) with { EmitTypeNames = names, EmitStackTrace = traces });
    }

    private static CompilerOptions Options(TestAssets assets, string source, params string[] libraries) =>
        new(assets.CompileSourceWithPortablePdb(Program, source, references: libraries), [assets.CoreLib, .. libraries],
            "EntryPoint", "Main", [], Optimization: FinalWasmOptimization.O0, EntryPointKind: CompilerEntryPointKind.ManagedExecutable,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"), WitWorld: "netwasm:platform/platform@1.0.0")
        { HotReloadAssemblies = [Program], IntermediateOutputPath = Program, CompiledUnits = true };
}
