// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface IReturnedLaneAccessPlanner
{
    // The accesses to the local in the block whose last instruction loads it whole, or null when one is not a lane's.
    ReturnedLaneAccesses? Plan(ImmutableArray<CilInstruction> instructions, int local, StructResultShape shape);
}
