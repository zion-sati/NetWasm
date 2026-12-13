// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed record ReachabilityInstructionRequest(
    MethodInstanceModel Method,
    CilMethodBody Body)
{
    // The part of the body each instruction is in, by index: 0 outside every guarded region, g for group g - 1 of
    // GroupCount (TypeSwitches.TypeSwitchPartition). Empty: the body is one part.
    public ImmutableArray<int> Groups { get; init; } = [];

    public int GroupCount { get; init; }
}
