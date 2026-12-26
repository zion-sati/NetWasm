// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

internal interface ILengthBoundReader
{
    // What the producer pushed, as the length of an array whose slot still holds that array at the guard, a block's last
    // instruction, less a constant.
    LengthBound? Read(HeldSlots slots, IReadOnlyDictionary<int, ArrayLengthLocal> lengths, DominatorTree dominators, int? producer, int guard);
}
