// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The instructions are matched past nops, the target is one instruction that pushes one value, and nothing may branch into
// the window or bound a protected region inside it.
internal sealed class CachedDelegateWindowFinder : ICachedDelegateWindowFinder
{
    public CachedDelegateWindow? Find(CilMethodBody body, int start, IReadOnlySet<int> entered)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(entered);
        var instructions = body.Instructions;
        var sequence = new InstructionSequence(instructions);
        var at = start;
        if (!Is(CilOperation.LoadStaticField) ||
            Next(CilOperation.Duplicate) is not { } copy ||
            Next(CilOperation.BranchIfTrue) is not { } test ||
            Next(CilOperation.Pop) is not { } drop ||
            Next(CilOperation.LoadNull, CilOperation.LoadStaticField, CilOperation.LoadArgument, CilOperation.LoadLocal) is not { } target ||
            Next(CilOperation.LoadFunction) is not { } function ||
            Next(CilOperation.NewObject) is not { } creation ||
            Next(CilOperation.Duplicate) is not { } keep ||
            Next(CilOperation.StoreStaticField) is not { } store ||
            store + 1 >= instructions.Length ||
            instructions[start].Operand != instructions[store].Operand ||
            instructions[test].Operand is not CilOperand.BranchTarget { Offset: var join } ||
            join != instructions[store + 1].Offset ||
            Enumerable.Range(start + 1, store - start).Any(position => entered.Contains(instructions[position].Offset)))
        {
            return null;
        }
        return new(start, copy, test, drop, target, function, creation, keep, store);

        bool Is(params ReadOnlySpan<CilOperation> operations) => operations.Contains(instructions[at].Operation);

        int? Next(params ReadOnlySpan<CilOperation> operations)
        {
            at = sequence.Next(at);
            return at < instructions.Length && Is(operations) ? at : null;
        }
    }
}
