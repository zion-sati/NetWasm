// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification;

// Reads the proofs the emitters read: the array bounds proof, the integer check proof and the exact array stores.
// An access to a rectangular array with only some dimensions proven can still fail the others, so its index exception
// is ruled out only when every dimension is proven.
internal sealed class RuledOutExceptionReader : IRuledOutExceptionReader
{
    public RuledOutExceptions Read(InstructionEmissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (header, instruction) = (request.Header, request.Instruction);
        var ruledOut = RuledOutExceptions.None;
        if (header.ArrayBoundsProof is { } bounds &&
            bounds.Describes(header.Instructions, header.Locals, header.LocalSignatureTypes) &&
            bounds.Contains(instruction))
        {
            if (bounds.ProvesNonNull(instruction.Offset)) ruledOut |= RuledOutExceptions.NullReference;
            if (bounds.AccessOffsets.Contains(instruction.Offset) || ProvesEveryDimension(bounds, instruction))
                ruledOut |= RuledOutExceptions.IndexOutOfRange;
        }
        if (header.IntegerCheckProof is { } integers)
        {
            if (integers.ProvesNonZeroDivisor(header.Instructions, instruction)) ruledOut |= RuledOutExceptions.DivideByZero;
            if (integers.ProvesNoOverflow(header.Instructions, instruction)) ruledOut |= RuledOutExceptions.Overflow;
        }
        if (request.Context.ExactArrayStores.Contains(instruction.Offset)) ruledOut |= RuledOutExceptions.ArrayTypeMismatch;
        return ruledOut;
    }

    private static bool ProvesEveryDimension(ArrayBoundsProof bounds, CilInstruction instruction) =>
        instruction.Operand is CilOperand.TypeIdentity { Value.ArrayRank: > 0 and var rank } &&
        Enumerable.Range(0, rank).All(dimension => bounds.ProvesDimension(instruction.Offset, dimension));
}
