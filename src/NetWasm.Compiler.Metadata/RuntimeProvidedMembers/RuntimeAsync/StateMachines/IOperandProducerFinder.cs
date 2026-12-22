// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IOperandProducerFinder
{
    // For each instruction that pops, the position of the one that pushed its deepest operand (a field access's object,
    // a call's first argument), or -1 where paths that join pushed it differently or a branch back reaches it with
    // values; null when a backward branch carries a value. `depths` are the stack depths before each reached offset.
    int[]? Find(CilMethodBody body, IReadOnlyDictionary<int, int> depths);
}
