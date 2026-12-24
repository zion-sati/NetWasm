// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface IAddressOffsetRangeFinder
{
    // The furthest each Unsafe offsetting of an address goes, in bytes, by the call's offset, where a range shows it
    // goes no further and not back.
    IReadOnlyDictionary<int, Int128> Find(ValidatedControlFlowGraph controlFlow);
}
