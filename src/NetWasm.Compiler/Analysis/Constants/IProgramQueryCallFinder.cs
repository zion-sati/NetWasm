// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IProgramQueryCallFinder
{
    // The program's bodies that call the query, each once. The core library is asked for the query only where a method of
    // its name is called.
    ImmutableArray<ManagedMethodBody> Find(ReachableProgram program);
}
