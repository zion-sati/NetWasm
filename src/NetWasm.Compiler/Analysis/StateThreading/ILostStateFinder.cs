// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface ILostStateFinder
{
    // By block, whether what the state's handled locals hold is unknown after it: in the handlers and filters that use them,
    // and where the block leaves through a finally, which may store one.
    ImmutableArray<bool> Find(StateThreadedMethod method);
}
