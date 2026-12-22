// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitExceptionGroupDescriber
{
    // The method's exception groups as its unit keeps them; null when the unit cannot.
    ImmutableArray<UnitExceptionGroup>? Describe(StructuredMethod method, ImmutableArray<CilExceptionRegion> regions);
}
