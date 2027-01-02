// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IStringAllocationFinder
{
    // The offsets of a method's calls that allocate a string and do nothing else.
    ImmutableHashSet<int> Find(StructuredMethod method);
}
