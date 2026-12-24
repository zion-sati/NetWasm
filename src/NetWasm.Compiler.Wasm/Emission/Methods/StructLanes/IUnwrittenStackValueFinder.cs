// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface IUnwrittenStackValueFinder
{
    // The evaluation-stack positions, by instruction, that hold a value one of the pushes put there without writing the
    // position's local: from the instruction after the push to the one that takes the value, the taking call left out.
    ImmutableHashSet<(int Offset, int Position)> Find(StructuredMethod method, ImmutableHashSet<int> pushes);
}
