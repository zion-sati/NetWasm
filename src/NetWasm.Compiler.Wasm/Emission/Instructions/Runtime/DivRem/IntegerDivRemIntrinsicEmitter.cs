// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;

// Lowers Math.DivRem on integers to a quotient and a remainder made of one division, in the result's frame temporary or in
// the scalar locals the result was promoted to.
internal sealed class IntegerDivRemIntrinsicEmitter(
    IDivRemOperationReader operations,
    IDivRemFrameResultEmitter frames,
    IDivRemPromotedResultEmitter promoted) : IRuntimeIntrinsicEmitter
{
    private readonly IDivRemOperationReader _operations = operations ?? throw new ArgumentNullException(nameof(operations));
    private readonly IDivRemFrameResultEmitter _frames = frames ?? throw new ArgumentNullException(nameof(frames));
    private readonly IDivRemPromotedResultEmitter _promoted = promoted ?? throw new ArgumentNullException(nameof(promoted));

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        var operation = _operations.Read(request);
        if (request.Instruction.Context.TransientAggregatePromotions.ProducerLocals.TryGetValue(
                request.Instruction.Instruction.Offset,
                out var result))
        {
            _promoted.Emit(operation, result, code);
            return;
        }
        _frames.Emit(operation, code);
    }
}
