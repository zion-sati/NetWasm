// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DelegateTargets;

internal interface IDelegateTargetLoadFinder
{
    // The loads of known delegates' targets into locals that hold nothing else, in the order they stand in the body.
    ImmutableArray<DelegateTargetLoad> Find(CilMethodBody body);
}
