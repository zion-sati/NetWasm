// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface IEnteredTryFinder
{
    // The tries that need an entry point: the re-entered ones, and those a branch from outside or a dispatch enters at
    // their first instruction. Any other leave keeps its target: one that enters a try is invalid.
    IReadOnlySet<ExceptionZone> Find(
        ImmutableArray<CilInstruction> instructions,
        ImmutableArray<CilExceptionRegion> regions,
        IReadOnlyDictionary<int, TryReentry> reentries);
}
