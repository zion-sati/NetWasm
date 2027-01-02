// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// The function the build evaluates for a startup snapshot: runtime setup, told that no host is present. No instance
// ever calls it, and the evaluation removes its export, so a shipped module holds what it did and not its code. It ends by
// clearing the memory that only setup read, which the module then does not hold either.
internal sealed class StartupSnapshotFunctionEmitter(
    IStaticDataLayout staticData,
    IRuntimeImportResolver imports,
    IAddressInstructionEmitter addresses,
    IGeneratedFunctionWriterFactory writers) : IStartupSnapshotFunctionEmitter
{
    private readonly IStaticDataLayout _staticData = staticData ?? throw new ArgumentNullException(nameof(staticData));
    private readonly IRuntimeImportResolver _imports = imports ?? throw new ArgumentNullException(nameof(imports));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));

    public byte[] Emit(int stateInitializerIndex, RuntimeImportSelection runtimeImports)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stateInitializerIndex);

        var code = _writers.Create();
        code.Bytes.Write([0]);
        Call(code, _imports.Resolve(RuntimeImportSymbol.StartupSnapshotBegin, runtimeImports));
        Call(code, stateInitializerIndex);
        foreach (var region in _staticData.SetupOnlyMemory)
        {
            Clear(code, region);
        }
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return code.Snapshots.Read();
    }

    private void Clear(GeneratedFunctionWriterLease code, MemoryRegion region)
    {
        _addresses.Emit(code.Instructions, region.Address);
        code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0)));
        _addresses.Emit(code.Instructions, region.Size);
        code.Instructions.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Prefixed, WasmInstructionOperand.PrefixedPair(WasmOpcodes.MemoryFill, 0)));
    }

    private static void Call(GeneratedFunctionWriterLease code, int functionIndex) =>
        code.Instructions.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)functionIndex)));
}
