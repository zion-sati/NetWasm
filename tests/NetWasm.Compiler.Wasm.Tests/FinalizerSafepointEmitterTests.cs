// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Support;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class FinalizerSafepointEmitterTests
{
    private static readonly RuntimeImportCatalog Imports = WasmRuntimeImports.CreateCatalog();
    private static readonly RuntimeImportSelection Selection =
        new(WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false, IncludeFinalization: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEntryWithATestCallsTheSafepointOnlyWhenFinalizersWait(bool tests)
    {
        var code = new EmitterTestSupport.RecordingInstructionWriter();

        new FinalizerSafepointEmitter(new RuntimeImportCallEmitter(Imports)).Emit(code,
            TestRuntimeInitialization.Create(512, Selection) with { EntryTests = tests ? new(null, 41) : null });

        var safepoint = (uint)Imports.Resolve(RuntimeImportSymbol.FinalizerSafepoint, Selection);
        var instructions = code.ToInstructions();
        Assert.Equal(tests ? [WasmOpcodes.Call, WasmOpcodes.If, WasmOpcodes.Call, WasmOpcodes.End] : [WasmOpcodes.Call],
            instructions.Select(static instruction => instruction.Opcode));
        Assert.Equal(tests ? [41u, safepoint] : [safepoint], instructions.Where(static instruction => instruction.Opcode == WasmOpcodes.Call)
            .Select(static instruction => instruction.Operand.UnsignedValue));
    }

    [Fact]
    public void NeedsItsArguments()
    {
        var emitter = new FinalizerSafepointEmitter(new RuntimeImportCallEmitter(Imports));

        Assert.Throws<ArgumentNullException>(() => new FinalizerSafepointEmitter(null!));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, TestRuntimeInitialization.Create(512, Selection)));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(new EmitterTestSupport.RecordingInstructionWriter(), null!));
    }
}
