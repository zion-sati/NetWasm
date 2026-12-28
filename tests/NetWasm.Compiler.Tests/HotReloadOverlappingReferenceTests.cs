// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A running program gains a type whose fields share an address, or its first use of one: the methods the edits leave alone answer
// for the object they are given.
public sealed class HotReloadOverlappingReferenceTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadOverlappingProgram";
    private const string Direct = "[StructLayout(LayoutKind.Explicit)] struct Both { [FieldOffset(0)] public object Any; [FieldOffset(0)] public ISpecial Held; }";
    private const string InStructs = "struct Wide { public object Any; } struct Special { public ISpecial Held; } [StructLayout(LayoutKind.Explicit)] struct Both { [FieldOffset(0)] public Wide W; [FieldOffset(0)] public Special N; }";

    [Theory]
    [InlineData(true, Direct, "new Both { Any = value == 2 ? s_any : s_special }.Held")]
    [InlineData(true, InStructs, "new Both { W = new Wide { Any = value == 2 ? s_any : s_special } }.N.Held")]
    [InlineData(false, Direct, "new Both { Any = value == 2 ? s_any : s_special }.Held")]
    [InlineData(false, InStructs, "new Both { W = new Wide { Any = value == 2 ? s_any : s_special } }.N.Held")]
    public void MethodsTheEditLeavesAloneAnswerForTheObject(bool addsTheType, string layout, string held)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, Source(addsTheType ? "" : layout, "s_special"));
            var edit = Compile(assets, memory, target, Source(layout, held));

            Assert.True(edit.Patch is not null, edit.RestartReason);
            byte[][] patches = [edit.Patch!];
            Assert.Equal([1070, 1070], programs.Run(assets.Directory, target, running, patches, 1));
            Assert.Equal([1070, 2005], programs.Run(assets.Directory, target, running, patches, 2));
        }
    }

    private static string Source(string layout, string held) => $$"""
        using System;
        using System.Runtime.InteropServices;
        interface ISpecial { int Sides(); }
        interface IOther { int Value(); }
        sealed class K1 : ISpecial { public int Number = 70; public int Sides() => Number; }
        sealed class K2 : IOther { public int Number = 5; public int Value() => Number; }
        {{layout}}
        public static class EntryPoint
        {
            private static ISpecial s_special = new K1();
            private static object s_any = new K2();
            public static int Run(int value) => Ask(Edited(value));
            private static ISpecial Edited(int value) => {{held}};
            private static int Ask(ISpecial held) => (held.GetType() == typeof(K1) ? 1 : 2) * 1000 + (held is IOther other ? other.Value() : held.Sides());
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        var options = new CompilerOptions(assets.CompileSourceWithCompilerAndPdb(Program, source), [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: FinalWasmOptimization.O0)
        {
            HotReloadAssemblies = [Program],
            Collector = programs.Collector,
            IntermediateOutputPath = Program,
            CompiledUnits = true,
        };
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }
}
