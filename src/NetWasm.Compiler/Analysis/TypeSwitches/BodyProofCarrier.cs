// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// The proofs speak of the instructions a rewrite keeps, at the same offsets.
internal sealed class BodyProofCarrier : IBodyProofCarrier
{
    public CilMethodBody Carry(CilMethodBody source, CilMethodBody rewritten)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(rewritten);
        return rewritten with
        {
            ArrayBoundsProof = source.ArrayBoundsProof is { } bounds && bounds.Instructions == source.Instructions
                ? bounds with { Instructions = rewritten.Instructions }
                : source.ArrayBoundsProof,
            IntegerCheckProof = source.IntegerCheckProof is { } checks && checks.Instructions == source.Instructions
                ? checks with { Instructions = rewritten.Instructions }
                : source.IntegerCheckProof,
        };
    }
}
