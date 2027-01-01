// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using Xunit;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class AddedTypeObjectFunctionEmitterTests
{
    private static readonly RuntimeImportSelection Selection = new(WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false, IncludeSharedArrays: true);
    private readonly RuntimeImportCatalog _imports = WasmRuntimeImports.CreateCatalog();
    private readonly IAddressInstructionEmitter _addresses = EmitterTestSupport.CreateAddressInstructions(new RecordingLayoutProvider(WasmTargetLayout.Wasm32));

    [Fact]
    public void NothingToRegisterIsAnEmptyFunction() =>
        Assert.Equal([0, WasmOpcodes.End], Emitter().Emit(new([], null), Selection));

    // Each run by its address, its count and the size of one, and then the table of the shared arrays by its address and its entries.
    [Fact]
    public void EachRunIsRegistered()
    {
        var register = (byte)_imports.Resolve(RuntimeImportSymbol.RegisterTypeObjects, Selection);

        Assert.Equal(new byte[]
        {
            0,
            WasmOpcodes.I32Constant, 40, WasmOpcodes.I32Constant, 3, WasmOpcodes.I32Constant, 8, WasmOpcodes.Call, register,
            WasmOpcodes.I32Constant, 48, WasmOpcodes.I32Constant, 1, WasmOpcodes.I32Constant, 8, WasmOpcodes.Call, register,
            WasmOpcodes.I32Constant, 56, WasmOpcodes.I32Constant, 5, WasmOpcodes.Call, (byte)_imports.Resolve(RuntimeImportSymbol.RegisterSharedArrays, Selection),
            WasmOpcodes.End,
        }, Emitter().Emit(new([new(40, 3, 8), new(48, 1, 8)], new(56, 5)), Selection));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("added", () => Emitter().Emit(null!, Selection));
        Assert.Throws<ArgumentNullException>("registrations", () => new AddedTypeObjectFunctionEmitter(null!, new GeneratedFunctionWriterFactory()));
        Assert.Throws<ArgumentNullException>("writers", () => new AddedTypeObjectFunctionEmitter(new TypeObjectRegistrationEmitter(_imports, _addresses), null!));
    }

    private AddedTypeObjectFunctionEmitter Emitter() => new(new TypeObjectRegistrationEmitter(_imports, _addresses), new GeneratedFunctionWriterFactory());
}
