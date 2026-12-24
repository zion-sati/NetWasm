// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IArrayStackValueReader
{
    // What each value on the stack is where the block's last instruction starts, top last: a slot's value, read since
    // the block last stored the slot, or the length of a slot's array; anything else is unknown.
    IReadOnlyList<ArrayStackValue> Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlySet<Slot> exposed);
}
