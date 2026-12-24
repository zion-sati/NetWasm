// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface IArgumentProducerFinder
{
    // The index of the instruction that pushed the value `depth` slots below the top of the stack the call finds, or null.
    int? Find(ImmutableArray<CilInstruction> instructions, int call, int depth);
}
