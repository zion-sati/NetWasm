// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IExactAllocationLocalFinder
{
    // The locals that only ever hold the object one class's allocations create.
    IReadOnlyDictionary<int, ExactLocal> Find(CilMethodBody body, StackSlotProducers producers);
}
