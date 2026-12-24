// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

// A barebones module's frames come from its own stack, whose pointer is global 0.
public sealed class BarebonesFrameTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AFrameIsTakenAndGivenBackInWholeAlignedSizes(WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var addresses = new AddressInstructionEmitter(layouts);
        var wide = target == WasmTarget.Wasm64;
        var code = new RecordingInstructionWriter();

        new StackPointerFrameAllocator(layouts, addresses).Allocate(code, 20, 3);
        new StackPointerFrameReleaser(addresses).Release(code, 3, 20);

        var instructions = code.ToInstructions();
        Assert.Equal(
        [
            WasmOpcodes.GlobalGet, wide ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant,
            wide ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract, WasmOpcodes.LocalTee, WasmOpcodes.GlobalSet,
            WasmOpcodes.LocalGet, wide ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant,
            wide ? WasmOpcodes.I64Add : WasmOpcodes.I32Add, WasmOpcodes.GlobalSet,
        ], instructions.Select(static instruction => instruction.Opcode));
        Assert.Equal((32L, 32L), (Constant(instructions[1], wide), Constant(instructions[6], wide)));
        Assert.Equal((3u, 3u), (instructions[3].Operand.UnsignedValue, instructions[5].Operand.UnsignedValue));
    }

    // stackalloc's size is known at run time: one the stack does not have traps instead of wrapping around.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ASizeKnownAtRunTimeIsCheckedAgainstTheStack(WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var wide = target == WasmTarget.Wasm64;
        var code = new RecordingInstructionWriter();

        new StackPointerFrameAllocator(layouts, new AddressInstructionEmitter(layouts)).Allocate(code, static writer =>
            writer.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(5))));

        var instructions = code.ToInstructions();
        Assert.Equal(
        [
            WasmOpcodes.LocalGet, WasmOpcodes.GlobalGet,
            wide ? WasmOpcodes.I64GreaterThanUnsigned : WasmOpcodes.I32GreaterThanUnsigned,
            WasmOpcodes.If, WasmOpcodes.Unreachable, WasmOpcodes.End,
            WasmOpcodes.GlobalGet, WasmOpcodes.LocalGet, wide ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract,
            wide ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant, wide ? WasmOpcodes.I64And : WasmOpcodes.I32And,
            WasmOpcodes.GlobalSet, WasmOpcodes.GlobalGet,
        ], instructions.Select(static instruction => instruction.Opcode));
        Assert.Equal(-16L, Constant(instructions[9], wide));
    }

    [Fact]
    public void TheRuntimeKeepsEveryOtherModulesFrames()
    {
        var layouts = new RecordingLayoutProvider();
        var imports = WasmRuntimeImports.CreateCatalog();
        var code = new RecordingInstructionWriter();

        new RuntimeValueFrameAllocator(new AddressInstructionEmitter(layouts), imports).Allocate(code, 20, 3);
        new RuntimeValueFrameReleaser(imports).Release(code, 3, 20);

        var instructions = code.ToInstructions();
        Assert.Equal(
            [WasmOpcodes.I32Constant, WasmOpcodes.Call, WasmOpcodes.LocalSet, WasmOpcodes.LocalGet, WasmOpcodes.Call],
            instructions.Select(static instruction => instruction.Opcode));
        Assert.Equal(20, instructions[0].Operand.SignedValue);
        Assert.Equal((uint)imports.Resolve(RuntimeImportSymbol.ValueFrameEnter), instructions[1].Operand.UnsignedValue);
        Assert.Equal((uint)imports.Resolve(RuntimeImportSymbol.ValueFrameLeave), instructions[4].Operand.UnsignedValue);
    }

    [Fact]
    public void NoFrameIsMappedForACollector() =>
        Assert.Same(ValueFrameReferenceMap.Empty, new UnmappedFrameReferencePlanner().Plan(null!, null!, null!, null));

    [Fact]
    public void EveryPartIsRequired()
    {
        var layouts = new RecordingLayoutProvider();
        var addresses = new AddressInstructionEmitter(layouts);
        var imports = WasmRuntimeImports.CreateCatalog();
        var code = new RecordingInstructionWriter();
        var stack = new StackPointerFrameAllocator(layouts, addresses);
        var runtime = new RuntimeValueFrameAllocator(addresses, imports);

        Assert.Throws<ArgumentNullException>("layouts", () => new StackPointerFrameAllocator(null!, addresses));
        Assert.Throws<ArgumentNullException>("addresses", () => new StackPointerFrameAllocator(layouts, null!));
        Assert.Throws<ArgumentNullException>("addresses", () => new StackPointerFrameReleaser(null!));
        Assert.Throws<ArgumentNullException>("addresses", () => new RuntimeValueFrameAllocator(null!, imports));
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new RuntimeValueFrameAllocator(addresses, null!));
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new RuntimeValueFrameReleaser(null!));
        Assert.Throws<ArgumentNullException>("code", () => { stack.Allocate(null!, 1, 1); });
        Assert.Throws<ArgumentNullException>("code", () => { stack.Allocate(null!, static _ => { }); });
        Assert.Throws<ArgumentNullException>("size", () => { stack.Allocate(code, null!); });
        Assert.Throws<ArgumentNullException>("code", () => { runtime.Allocate(null!, static _ => { }); });
        Assert.Throws<ArgumentNullException>("size", () => { runtime.Allocate(code, null!); });
        Assert.Throws<ArgumentNullException>("code", () => { new StackPointerFrameReleaser(addresses).Release(null!, 1, 1); });
        Assert.Throws<ArgumentNullException>("code", () => { new RuntimeValueFrameReleaser(imports).Release(null!, 1, 1); });
    }

    private static long Constant(WasmInstruction instruction, bool wide) =>
        wide ? instruction.Operand.Signed64Value : instruction.Operand.SignedValue;
}
