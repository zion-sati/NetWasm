// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface ICallResultReadPlanner
{
    // The reads of the local the instruction after the call at the index stores its result into, when they are all the
    // local's other references; empty when one is not a lane's or something before the last may take the lanes.
    ImmutableArray<CallResultRead> Plan(ImmutableArray<CilInstruction> instructions, int call, int local, int references,
        StructResultShape shape);
}
