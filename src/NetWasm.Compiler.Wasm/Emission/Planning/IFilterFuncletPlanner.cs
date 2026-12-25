// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IFilterFuncletPlanner
{
    // A filter the running program has keeps its number; any other gets one no filter of its had.
    FilterFuncletPlan Plan(IEnumerable<StructuredMethodEmission> methods, ImmutableDictionary<string, int> running);
}
