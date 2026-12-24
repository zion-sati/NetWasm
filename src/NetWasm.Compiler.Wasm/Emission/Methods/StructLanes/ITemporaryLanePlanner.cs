// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface ITemporaryLanePlanner
{
    // How the block builds the local before the instruction at `load` loads it whole for the call at `call`, or null when
    // the local cannot live in lanes.
    TemporaryLanes? Plan(ImmutableArray<CilInstruction> instructions, int local, int load, int call, StructResultShape shape);
}
