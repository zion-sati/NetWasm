// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal sealed class ArrayFirstAccessEmitter(IArrayMetadataReadEmitter reads) : IArrayFirstAccessEmitter
{
    private readonly IArrayMetadataReadEmitter _reads = reads ?? throw new ArgumentNullException(nameof(reads));

    public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, int arrayLocal)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        var arrays = request.Context.ArrayMetadata;
        if (!arrays.Plan.FirstAccesses.Accesses.Contains(request.Instruction.Offset)) return;
        _reads.Emit(code, request.Context, arrayLocal, arrays.Slots[arrays.Plan.Accesses[request.Instruction.Offset]]);
    }
}
