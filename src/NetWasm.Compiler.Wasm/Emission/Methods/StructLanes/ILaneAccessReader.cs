// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface ILaneAccessReader
{
    // What the block does through the addresses of a struct local that the instructions at the indexes push; null when an
    // address goes to anything but a field that is one of the shape's lanes, or a clear of the whole local.
    LaneAccesses? Read(ImmutableArray<CilInstruction> instructions, ImmutableArray<int> pushes, StructResultShape shape);
}
