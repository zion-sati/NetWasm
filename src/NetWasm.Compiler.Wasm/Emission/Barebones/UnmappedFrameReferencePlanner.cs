// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Values;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// Maps no reference in a frame: nothing collects them.
internal sealed class UnmappedFrameReferencePlanner : IValueFrameReferenceMapPlanner
{
    public ValueFrameReferenceMap Plan(
        StructuredMethodHeader header,
        ValueFrameLayout layout,
        FilterEnvironmentLayout filters,
        ManagedAggregateSsaPlan? aggregates) => ValueFrameReferenceMap.Empty;
}
