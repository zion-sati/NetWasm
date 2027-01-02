// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// Only a guard that compares two int32 values: the index is then the very value an element access takes, neither widened for
// the comparison nor narrowed after it.
internal sealed class Int32GuardReader(IArrayIndexGuardReader guards) : IArrayIndexGuardReader
{
    private readonly IArrayIndexGuardReader _guards = guards ?? throw new ArgumentNullException(nameof(guards));

    public ArrayIndexGuard? Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlySet<Slot> exposed)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(block);
        return controlFlow.InstructionEntryStacks[block.Instructions[^1].Offset] is [.., CliValueKind.I4, CliValueKind.I4]
            ? _guards.Read(controlFlow, block, exposed)
            : null;
    }
}
