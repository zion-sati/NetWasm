// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface IElementAddressBoundsFinder
{
    // The array index bounds where each Unsafe.Add starts, by the call's offset.
    IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Find(ValidatedControlFlowGraph controlFlow);
}
