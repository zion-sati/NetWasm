// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal interface IRepeatedCleanupRemover
{
    // The body without the fault handlers that only do what the finally right around them does first, with one of the calls.
    CilMethodBody Remove(CilMethodBody body, ImmutableArray<CleanupCall> calls);
}
