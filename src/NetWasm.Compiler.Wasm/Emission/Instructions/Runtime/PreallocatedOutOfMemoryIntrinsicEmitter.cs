// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

// PreallocatedOutOfMemoryException.Instance: the OutOfMemoryException the
// compiler froze in static data, thrown when not even a new one fits.
internal sealed class PreallocatedOutOfMemoryIntrinsicEmitter(IManagedExceptionObjectProvider exceptions)
    : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        var address = exceptions.GetExceptionObject(ManagedExceptionKind.OutOfMemory);
        code.Write(WasmInstruction.Constant(address, request.Target.UsesMemory64));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)request.Local(0, CliValueKind.ManagedReference))));
    }
}
