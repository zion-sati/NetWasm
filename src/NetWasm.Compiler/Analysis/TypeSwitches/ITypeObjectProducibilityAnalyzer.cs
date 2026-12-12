// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeObjectProducibilityAnalyzer
{
    // The canonical names of the types whose Type object the program can make, or null when it can make any registered
    // type's (a scan of the type table is reachable).
    ImmutableHashSet<string>? Producible(ReachableProgram program);
}
