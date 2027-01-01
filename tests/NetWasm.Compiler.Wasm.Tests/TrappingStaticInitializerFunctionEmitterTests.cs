// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class TrappingStaticInitializerFunctionEmitterTests
{
    private static readonly StaticInitializerFunction Initializer = new("owner", 101, 71, 240);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheConstructorRunsBetweenTheTwoGuardStatesAndNothingElseIsCalled(WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var writers = new StaticInitializerRecordingWriters();

        new TrappingStaticInitializerFunctionEmitter(layouts, new AddressInstructionEmitter(layouts), new StaticConstructorCallEmitter(), writers)
            .Emit(Initializer, new([Initializer], null));

        var code = writers.Instructions.ToInstructions();
        var address = target == WasmTarget.Wasm64 ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant;
        Assert.Equal(
        [
            address, WasmOpcodes.I32Load, WasmOpcodes.I32EqualZero, WasmOpcodes.If,
            address, WasmOpcodes.I32Constant, WasmOpcodes.I32Store,
            WasmOpcodes.Call,
            address, WasmOpcodes.I32Constant, WasmOpcodes.I32Store,
            WasmOpcodes.End, WasmOpcodes.End,
        ], code.Select(static instruction => instruction.Opcode));
        Assert.Equal((1, 71u, 2), (code[5].Operand.SignedValue, code[7].Operand.UnsignedValue, code[9].Operand.SignedValue));
        Assert.All(code.Where(instruction => instruction.Opcode == address && instruction.Operand.SignedValue is not (1 or 2)),
            instruction => Assert.Equal(240L,
                target == WasmTarget.Wasm64 ? instruction.Operand.Signed64Value : instruction.Operand.SignedValue));
    }

    // The exception is caught around the call, and nothing after it runs.
    [Fact]
    public void AProgramThatThrowsStopsWhenAConstructorDoes()
    {
        var code = new RecordingInstructionWriter();

        new StoppingStaticConstructorCallEmitter().Emit(code, 71);

        Assert.Equal(
        [
            WasmOpcodes.Block, WasmOpcodes.Block, WasmOpcodes.TryTable, WasmOpcodes.Call, WasmOpcodes.End, WasmOpcodes.Branch,
            WasmOpcodes.End, WasmOpcodes.Unreachable, WasmOpcodes.End,
        ], code.ToInstructions().Select(static instruction => instruction.Opcode));
        Assert.Equal((71u, 1u), (code.ToInstructions()[3].Operand.UnsignedValue, code.ToInstructions()[5].Operand.UnsignedValue));
        Assert.Throws<ArgumentNullException>("code", () => new StoppingStaticConstructorCallEmitter().Emit(null!, 71));
        Assert.Throws<ArgumentNullException>("code", () => new StaticConstructorCallEmitter().Emit(null!, 71));
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(WasmTarget.Wasm32));
        var addresses = new AddressInstructionEmitter(layouts);
        var constructors = new StaticConstructorCallEmitter();
        var writers = new StaticInitializerRecordingWriters();
        var emitter = new TrappingStaticInitializerFunctionEmitter(layouts, addresses, constructors, writers);

        Assert.Throws<ArgumentNullException>("layouts", () => new TrappingStaticInitializerFunctionEmitter(null!, addresses, constructors, writers));
        Assert.Throws<ArgumentNullException>("addresses", () => new TrappingStaticInitializerFunctionEmitter(layouts, null!, constructors, writers));
        Assert.Throws<ArgumentNullException>("constructors", () => new TrappingStaticInitializerFunctionEmitter(layouts, addresses, null!, writers));
        Assert.Throws<ArgumentNullException>("writers", () => new TrappingStaticInitializerFunctionEmitter(layouts, addresses, constructors, null!));
        Assert.Throws<ArgumentNullException>("initializer", () => emitter.Emit(null!, new([], null)));
        Assert.Throws<ArgumentNullException>("plan", () => emitter.Emit(Initializer, null!));
    }
}
