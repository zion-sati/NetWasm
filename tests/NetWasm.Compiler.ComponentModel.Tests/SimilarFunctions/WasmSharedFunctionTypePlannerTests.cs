// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmSharedFunctionTypePlannerTests
{
    private const byte CallOpcode = 0x10;
    private static readonly byte[] Module = FunctionModule();

    // The slot comes first, then the constants: i32, i64, f32 and f64 by their instructions.
    [Fact]
    public void TheSlotAndTheConstantsFollowTheParameters()
    {
        var types = new WasmSharedFunctionTypePlanner().Plan(Module, [Shared([0x41, 0x42, 0x43, 0x44, CallOpcode], [0, 1, 2, 3], [4])]);

        Assert.Equal([3u], types.Indices);
        Assert.Equal(FuncType([I32, I32, I32, I64, F32, F64], [I32]), Assert.Single(types.Added));
    }

    [Fact]
    public void EqualTypesAreAddedOnce()
    {
        var types = new WasmSharedFunctionTypePlanner().Plan(
            Module, [Shared([0x41], [0], []), Shared([CallOpcode], [], [0]), Shared([0x42], [0], [])]);

        Assert.Equal([3u, 3u, 4u], types.Indices);
        Assert.Equal([FuncType([I32, I32], [I32]), FuncType([I32, I64], [I32])], types.Added);
    }

    [Fact]
    public void ATypeTheModuleHasIsUsed()
    {
        var types = new WasmSharedFunctionTypePlanner().Plan(Module, [Shared([], [], [])]);

        Assert.Equal([0u], types.Indices);
        Assert.Empty(types.Added);
    }

    // A module may declare one type twice; either index names it.
    [Fact]
    public void ATypeTheModuleDeclaresTwiceIsTheFirst()
    {
        var module = Module(Section(1, Vec(FuncType([I32], []), FuncType([I32], []))));

        Assert.Equal([0u], new WasmSharedFunctionTypePlanner().Plan(module, [Shared([], [], [])]).Indices);

        static byte[] Module(byte[] section) => WasmModuleBytes.Module(section);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new WasmSharedFunctionTypePlanner().Plan(null!, []));
        Assert.Throws<ArgumentNullException>(() => new WasmSharedFunctionTypePlanner().Plan(Module, null!));
    }

    private static WasmSharedFunction Shared(byte[] opcodes, int[] constants, int[] callees) =>
        new(Copies(opcodes, new long[opcodes.Length]), 1, [], constants, callees);
}
