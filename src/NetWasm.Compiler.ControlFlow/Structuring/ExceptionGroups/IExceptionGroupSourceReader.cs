// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// The exception groups of a method's regions, one for the regions of each protected block. A group whose protected code is
// all unreachable is left out: the CIL graph keeps every region for lexical transfer validation, but only executable
// protected code owns a group.
internal interface IExceptionGroupSourceReader
{
    ExceptionGroupSource[] Read(ControlFlowGraph graph, ImmutableArray<CilExceptionRegion> regions);
}
