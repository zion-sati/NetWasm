// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// One forward pass over a persistent stack of producers: a push links to the slot below, so a branch keeps its stack for
// its target at no cost, and a join compares two stacks only down to the slot they share.
internal sealed class OperandProducerFinder : IOperandProducerFinder
{
    public int[]? Find(CilMethodBody body, IReadOnlyDictionary<int, int> depths)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(depths);
        const int Empty = -1;
        const int Unreached = -2;
        var instructions = body.Instructions;
        var pushedBy = new List<int>();
        var below = new List<int>();
        int Push(int producer, int under)
        {
            pushedBy.Add(producer);
            below.Add(under);
            return pushedBy.Count - 1;
        }
        // The right stack is always one a reached instruction has.
        int Merge(int left, int right)
        {
            if (left == Unreached) return right;
            var differing = new List<int>();
            while (left != right && left != Empty && right != Empty)
            {
                differing.Add(pushedBy[left] == pushedBy[right] ? pushedBy[left] : -1);
                left = below[left];
                right = below[right];
            }
            for (var index = differing.Count - 1; index >= 0; index--) left = Push(differing[index], left);
            return left;
        }
        var incoming = new Dictionary<int, int>();
        void Send(int offset, int stack) => incoming[offset] = Merge(incoming.GetValueOrDefault(offset, Unreached), stack);
        foreach (var region in body.ExceptionRegions)
        {
            var exception = region.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter;
            Send(region.HandlerOffset, exception ? Push(-1, Empty) : Empty);
            if (region.FilterOffset is { } filter) Send(filter, Push(-1, Empty));
        }
        var producers = new int[instructions.Length];
        Array.Fill(producers, -1);
        var stack = Empty;
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (incoming.Remove(instruction.Offset, out var joined)) stack = Merge(stack, joined);
            if (!depths.TryGetValue(instruction.Offset, out var depth) ||
                CilWalkEffects.Of(instruction, depth) is not var (pops, pushes))
            {
                stack = Unreached;
                continue;
            }
            // Reached only by a branch back (a loop's body): its slots' producers are unknown here.
            if (stack == Unreached)
            {
                stack = Empty;
                for (var slot = 0; slot < depth; slot++) stack = Push(-1, stack);
            }
            var after = stack;
            for (var pop = 0; pop < pops; pop++)
            {
                if (after == Empty) return null;
                if (pop == pops - 1) producers[index] = pushedBy[after];
                after = below[after];
            }
            for (var push = 0; push < pushes; push++) after = Push(index, after);
            var carried = instruction.Operation == CilOperation.Leave ? Empty : after;
            foreach (var target in CilOperands.BranchTargets(instruction.Operand))
            {
                if (target <= instruction.Offset)
                {
                    if (carried != Empty) return null;
                    continue;
                }
                Send(target, carried);
            }
            stack = instruction.Operation is CilOperation.Branch or CilOperation.Leave or CilOperation.Return or
                CilOperation.Throw or CilOperation.Rethrow or CilOperation.EndFinally or CilOperation.EndFilter
                ? Unreached
                : after;
        }
        return producers;
    }
}
