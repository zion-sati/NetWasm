// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// What a versioned loop's failed test runs.
internal interface ILoopVersionFallback
{
    // The instructions a failed test runs in place of the jump into the original loop at `jump`, where the tests also
    // run after each of `entries` (the loop's other ways in); empty keeps that jump, and the original loop beside the
    // copy.
    ImmutableArray<CilInstruction> Fallback(CilMethodBody body, int jump, IReadOnlyList<int> entries);
}
