// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;

internal sealed class ArrayNullCheckEmitter(
    IAddressInstructionEmitter addresses,
    IConditionalExceptionEmitter throws) : IArrayNullCheckEmitter
{
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IConditionalExceptionEmitter _throws = throws ?? throw new ArgumentNullException(nameof(throws));

    public void Emit(RectangularAddressSite site, IWasmInstructionWriter code)
    {
        var instruction = site.Instruction;
        var offset = instruction.Instruction.Offset;
        // An earlier access to the same array may already have checked it.
        if (site.Request.ArrayChecked ||
            instruction.Context.ArrayMetadata.Plan.CheckedAccesses.Contains(offset) ||
            site.Proof?.ProvesNonNull(offset) == true)
        {
            return;
        }

        AddressCode.Get(code, site.ArrayLocal);
        _addresses.Emit(code, AddressOperation.EqualZero);
        _throws.Emit(code, ManagedExceptionKind.NullReference, instruction.Context.ManagedThrowFunction);
    }
}
