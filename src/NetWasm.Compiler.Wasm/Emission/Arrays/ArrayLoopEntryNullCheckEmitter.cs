// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal sealed class ArrayLoopEntryNullCheckEmitter(
    IAddressInstructionEmitter addresses,
    IImplicitExceptionEmitter exceptions,
    IArrayMetadataReadEmitter reads) : IArrayLoopEntryNullCheckEmitter
{
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IImplicitExceptionEmitter _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));
    private readonly IArrayMetadataReadEmitter _reads = reads ?? throw new ArgumentNullException(nameof(reads));

    public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, StructuredBlockId loopCondition)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        if (!context.ArrayMetadata.Plan.EntryNullChecks.TryGetValue(loopCondition, out var checks)) return;
        var read = context.ArrayMetadata.Plan.EntryReads.Loops.GetValueOrDefault(loopCondition, []);
        // The loop's condition would make these checks first on its first evaluation.
        foreach (var slot in checks)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
                WasmInstructionOperand.Unsigned((uint)slot.Local(context))));
            _addresses.Emit(code, AddressOperation.EqualZero);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.If,
                WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            _exceptions.Emit(code, ManagedExceptionKind.NullReference, context.ManagedThrowFunction);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
            if (read.Contains(slot)) _reads.Emit(code, context, slot.Local(context), context.ArrayMetadata.Slots[slot]);
        }
    }
}
