// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;

internal interface ICallLocalFinder
{
    // The candidate locals each calling instruction after the loops must find already stored, by the instruction's offset.
    ImmutableDictionary<int, ImmutableArray<int>> Find(
        LoopedBody body, ImmutableHashSet<int> candidates, CallLifetimeFlow flow);
}
