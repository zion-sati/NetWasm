// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;

internal sealed class BlockFrameAddressEmitter(IValueFrameAddressEmitter addresses) : IBlockFrameAddressEmitter
{
    private readonly IValueFrameAddressEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, StructuredBlockId block)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        if (!context.BlockFrameAddresses.LocalsByBlock.TryGetValue(block, out var locals)) return;
        foreach (var local in locals)
        {
            _addresses.Emit(code, context, context.ValueLayout.LocalOffsets[local]);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet,
                WasmInstructionOperand.Unsigned((uint)(context.LocalBase + local))));
        }
    }
}
