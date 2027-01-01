// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.StructParameters;

internal interface IUnchangedParameterReadFinder
{
    // The positions of the ldarga instructions of the argument that only read it, where it still holds what its caller
    // passed.
    ImmutableArray<int> Find(ManagedMethodBody method, int argument);
}
