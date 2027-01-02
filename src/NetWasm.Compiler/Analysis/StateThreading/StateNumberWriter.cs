// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal sealed class StateNumberWriter : IStateNumberWriter
{
    public void Write(StateWalk walk, CilInstruction source, int number, bool fromState)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(source);
        walk.Stack.Push(new(number, fromState, walk.Kept.Count));
        walk.Kept.Add(source with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(number) });
    }
}
