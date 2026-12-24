// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

// From each instruction's pops and pushes, a handler starting with the exception (catch, filter) or with nothing (finally,
// fault), and leave emptying the stack; null for a body with an instruction whose effect this does not follow, or with two
// depths at one instruction.
internal sealed class CilStackDepthReader : ICilStackDepthReader
{
    public IReadOnlyDictionary<int, int>? Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var positions = body.Instructions.Select((instruction, index) => (instruction.Offset, index))
            .ToDictionary(item => item.Offset, item => item.index);
        var depths = new Dictionary<int, int>();
        var work = new Stack<int>();
        bool Reach(int offset, int depth)
        {
            if (!positions.ContainsKey(offset)) return false;
            if (depths.TryGetValue(offset, out var known)) return known == depth;
            depths.Add(offset, depth);
            work.Push(offset);
            return true;
        }
        if (body.Instructions.IsEmpty) return depths;
        Reach(body.Instructions[0].Offset, 0);
        foreach (var region in body.ExceptionRegions)
        {
            var exception = region.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter ? 1 : 0;
            if (!Reach(region.HandlerOffset, exception)) return null;
            if (region.FilterOffset is { } filter && !Reach(filter, 1)) return null;
        }
        while (work.Count != 0)
        {
            var offset = work.Pop();
            var instruction = body.Instructions[positions[offset]];
            var before = depths[offset];
            if (CilWalkEffects.Of(instruction, before) is not var (pops, pushes) || pops > before) return null;
            var after = before - pops + pushes;
            switch (instruction.Operation)
            {
                case CilOperation.Leave:
                    if (!Reach(((CilOperand.BranchTarget)instruction.Operand).Offset, 0)) return null;
                    continue;
                case CilOperation.Branch:
                    if (!Reach(((CilOperand.BranchTarget)instruction.Operand).Offset, after)) return null;
                    continue;
                case CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or CilOperation.EndFinally or
                    CilOperation.EndFilter:
                    continue;
            }
            if (instruction.Operand is CilOperand.BranchTarget target && !Reach(target.Offset, after)) return null;
            if (!Reach(instruction.NextOffset, after)) return null;
        }
        return depths;
    }
}
