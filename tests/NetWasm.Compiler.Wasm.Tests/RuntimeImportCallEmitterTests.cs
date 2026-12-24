// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class RuntimeImportCallEmitterTests
{
    // The index is the one the function has among the selected imports, not in the whole catalog.
    [Fact]
    public void CallsTheFunctionAtItsSelectedIndex()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false, IncludeFinalization: true);
        var code = new RecordingInstructionWriter();

        new RuntimeImportCallEmitter(imports).Emit(code, RuntimeImportSymbol.FinalizerSafepoint, selection);

        var call = Assert.Single(code.ToInstructions());
        Assert.Equal(WasmOpcodes.Call, call.Opcode);
        Assert.Equal((uint)imports.Resolve(RuntimeImportSymbol.FinalizerSafepoint, selection), call.Operand.UnsignedValue);
    }

    [Fact]
    public void NeedsCode() => Assert.Throws<ArgumentNullException>(() =>
        new RuntimeImportCallEmitter(WasmRuntimeImports.CreateCatalog()).Emit(null!, RuntimeImportSymbol.HandleNew, default));
}
