// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IPureInstructionEffectReader
{
    // What an instruction that only computes a number consumes, and the kind of the one value it produces, given the
    // entry stack it pops from and the divisor a division or remainder is known to have (null when unknown); null for
    // anything that reads memory, calls, may trap, or produces a reference.
    (int Pops, CliValueKind Result)? Read(
        CilMethodBody body,
        CilInstruction instruction,
        ImmutableArray<CliValueKind> entry,
        long? divisor);
}
