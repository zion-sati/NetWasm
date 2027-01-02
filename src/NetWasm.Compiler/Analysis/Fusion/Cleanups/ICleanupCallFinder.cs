// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal interface ICleanupCallFinder
{
    // The planned calls in finally handlers whose protected block has a planned call of a method with a fault handler, which
    // may clean up what the finally does.
    ImmutableArray<CleanupCall> Find(DirectCalls direct);
}
