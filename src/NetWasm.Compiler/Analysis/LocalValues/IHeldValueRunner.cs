// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

internal interface IHeldValueRunner
{
    // What the store at index of code, instructions of method that run one after the other, leaves its local with, from what
    // the locals hold ahead of it.
    HeldValue Run(LocalMethod method, ImmutableArray<CilInstruction> code, int index, IReadOnlyList<HeldValue> held);
}
