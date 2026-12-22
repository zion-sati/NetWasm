// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IMethodOutlineBuilder
{
    // The method's stand-in with the exception groups its unit keeps; null when they do not fit the body.
    StructuredMethod? Build(ManagedMethodBody method, ImmutableArray<UnitExceptionGroup> groups, StructuredMethodOutline outline);
}
