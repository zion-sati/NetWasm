// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal interface ICalleeRegionImporter
{
    // Gives the method being written the callee's exception regions, at the offsets its instructions land on.
    void Import(
        ImmutableArray<CilExceptionRegion> regions, CalleeLocals locals, IReadOnlyDictionary<int, int> offsets, InliningOutput output);
}
