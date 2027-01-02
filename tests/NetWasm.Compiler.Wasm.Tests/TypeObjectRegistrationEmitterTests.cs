// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Encoding;
using Xunit;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class TypeObjectRegistrationEmitterTests
{
    private static readonly RuntimeImportSelection Selection = new(WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false, IncludeSharedArrays: true);
    private readonly RuntimeImportCatalog _imports = WasmRuntimeImports.CreateCatalog();
    private readonly RecordingLayoutProvider _layouts = new(WasmTargetLayout.Wasm32);

    // Each run by its address, its count and the size of one.
    [Fact]
    public void EachRunIsRegistered()
    {
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var register = WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)_imports.Resolve(RuntimeImportSymbol.RegisterTypeObjects, Selection)));

        Emitter().Emit(writer, [new(40, 3, 8), new(48, 1, 8)], Selection);

        Assert.Equal([Constant(40), Constant(3), Constant(8), register, Constant(48), Constant(1), Constant(8), register], writer.ToInstructions());

        static WasmInstruction Constant(int value) => WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(value));
    }

    [Fact]
    public void TheTableOfSharedArraysIsRegisteredByItsAddressAndItsEntries()
    {
        var writer = new EmitterTestSupport.RecordingInstructionWriter();

        Emitter().Emit(writer, new SharedArrayTargetTable(40, 3), Selection);

        Assert.Equal(
        [
            WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(40)), WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(3)),
            WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)_imports.Resolve(RuntimeImportSymbol.RegisterSharedArrays, Selection))),
        ], writer.ToInstructions());
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("code", () => Emitter().Emit(null!, new SharedArrayTargetTable(40, 3), Selection));
        Assert.Throws<ArgumentNullException>("table", () => Emitter().Emit(new EmitterTestSupport.RecordingInstructionWriter(), null!, Selection));
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new TypeObjectRegistrationEmitter(null!, EmitterTestSupport.CreateAddressInstructions(_layouts)));
        Assert.Throws<ArgumentNullException>("addresses", () => new TypeObjectRegistrationEmitter(_imports, null!));
        Assert.Throws<ArgumentNullException>("code", () => Emitter().Emit(null!, [], Selection));
    }

    private TypeObjectRegistrationEmitter Emitter() => new(_imports, EmitterTestSupport.CreateAddressInstructions(_layouts));
}
