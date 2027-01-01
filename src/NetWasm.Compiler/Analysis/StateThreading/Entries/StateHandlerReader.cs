// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// An iterator says in its state whether it has an enumerator to dispose, and its handler tests that first. Each number the
// state is set to runs the handler: one that leads to its end through tests of the state alone, or of a copy only the handler
// has, makes it do nothing.
internal sealed class StateHandlerReader(IStateOperationEvaluator operations) : IIdleHandlerReader
{
    private readonly IStateOperationEvaluator _operations = operations ?? throw new ArgumentNullException(nameof(operations));

    public IdleHandler? Read(ControlFlowGraph graph, CilExceptionRegion region)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(region);
        var body = graph.MethodBody;
        var handler = body.Instructions.Where(instruction => instruction.Offset >= region.HandlerOffset &&
            instruction.Offset < region.HandlerOffset + region.HandlerLength && instruction.Operation != CilOperation.Nop).ToArray();
        if (handler is not [{ Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }, ..] ||
            body.Instructions.Any(instruction => instruction.Operation == CilOperation.LoadLocalAddress && Is(instruction, local)))
        {
            return null;
        }

        var own = OwnLocals(body, region);
        var idle = new Dictionary<int, bool>();
        var stores = ImmutableHashSet.CreateBuilder<int>();
        foreach (var code in graph.Blocks.Select(static block => block.Instructions))
        {
            for (var index = 1; index < code.Length; index++)
            {
                if (code[index].Operation != CilOperation.StoreLocal || !Is(code[index], local) ||
                    code[index - 1] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var number } }) continue;
                if (!idle.TryGetValue(number, out var does)) idle.Add(number, does = IsIdle(handler, own, new() { [local] = number }));
                if (does) stores.Add(code[index].Offset);
            }
        }

        return stores.Count == 0 ? null : new([local], stores.ToImmutable(), Clears: false);
    }

    // Known are the numbers the locals hold.
    private bool IsIdle(CilInstruction[] handler, HashSet<int> own, Dictionary<int, int> known)
    {
        var stack = new Stack<int>();
        for (var index = 0; ;)
        {
            var instruction = handler[index];
            int? target = null;
            switch (instruction.Operation)
            {
                case CilOperation.EndFinally:
                    return true;
                case CilOperation.LoadLocal when known.TryGetValue(Local(instruction), out var number):
                    stack.Push(number);
                    break;
                case CilOperation.StoreLocal when own.Contains(Local(instruction)):
                    known[Local(instruction)] = stack.Pop();
                    break;
                case CilOperation.LoadInt32:
                    stack.Push(((CilOperand.ConstantI4)instruction.Operand).Value);
                    break;
                case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                    if (stack.Pop() != 0 == (instruction.Operation == CilOperation.BranchIfTrue)) target = Target(instruction);
                    break;
                case CilOperation.Branch:
                    target = Target(instruction);
                    break;
                default:
                    if (stack.Count < 2) return false;
                    var right = stack.Pop();
                    if (_operations.Evaluate(instruction.Operation, stack.Pop(), right) is not { } result) return false;
                    if (instruction.Operand is not CilOperand.BranchTarget) stack.Push(result);
                    else if (result != 0) target = Target(instruction);
                    break;
            }

            // Only ahead, so the walk comes to the handler's end. A branch to a nop goes on at the code after it.
            if (target <= instruction.Offset) return false;
            index = target is { } offset ? Array.FindIndex(handler, next => next.Offset >= offset) : index + 1;
        }
    }

    // The locals only the handler uses.
    private static HashSet<int> OwnLocals(CilMethodBody body, CilExceptionRegion region)
    {
        var used = body.Instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress)
            .ToLookup(instruction => region.Handles(instruction.Offset), Local);
        return [.. used[true].Except(used[false])];
    }

    private static int Target(CilInstruction branch) => ((CilOperand.BranchTarget)branch.Operand).Offset;

    private static bool Is(CilInstruction instruction, int local) => Local(instruction) == local;

    private static int Local(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;
}
