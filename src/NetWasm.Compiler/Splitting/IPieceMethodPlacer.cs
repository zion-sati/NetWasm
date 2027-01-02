// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Splitting;

internal interface IPieceMethodPlacer
{
    // The methods each piece holds, in piece order, given each piece's lambdas, what runs before each piece loads, and what
    // runs whichever pieces have loaded. Every other method stays in the main module, as `library` (LazyModule's own) does.
    ImmutableArray<CodeSplittingPiecePlan> Place(ReachableProgram program, IReadOnlySet<EntityKey> library,
        ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> roots,
        IReadOnlyDictionary<string, MethodsBeforeLoad> before, MethodsBeforeLoad everRun);
}
