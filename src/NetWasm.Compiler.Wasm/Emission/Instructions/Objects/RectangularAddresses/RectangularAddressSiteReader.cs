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

internal sealed class RectangularAddressSiteReader(
    IEvaluationStackLocalReader locals,
    IBoundsProofReader proofs) : IRectangularAddressSiteReader
{
    private readonly IEvaluationStackLocalReader _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IBoundsProofReader _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));

    public RectangularAddressSite Read(RectangularArrayElementAddressRequest request)
    {
        var instruction = request.Instruction;
        var arrayType = instruction.Instruction.Operand is CilOperand.TypeIdentity { Value.Shape: CliTypeShape.Array } type
            ? type.Value
            : throw new InvalidOperationException("rectangular-array instruction has no array type operand");
        return new(
            request,
            arrayType,
            arrayType.ElementType!,
            _locals.Read(instruction.Context, request.ArraySlot, CliValueKind.ManagedReference),
            _proofs.Read(instruction));
    }
}
