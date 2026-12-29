// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// The locals that make the handler do nothing where all of them are null, or only clear locals nothing outside the region
// reads: it tests each before it uses it, or tests it cast to IDisposable, as an iterator over any enumerable does. The
// region itself could read those it clears if the method caught the exception and came back.
internal sealed class NullHandlerReader : IIdleHandlerReader
{
    // A value of the handler where all it tests are null, and the local that is null if it is one.
    private readonly record struct Value(bool IsNull, int? Local);

    public IdleHandler? Read(ControlFlowGraph graph, CilExceptionRegion region)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(region);
        var body = graph.MethodBody;
        var handler = body.Instructions.Where(instruction => IsHandler(region, instruction.Offset) && instruction.Operation != CilOperation.Nop).ToArray();
        var tested = new HashSet<int>();
        var stored = new Dictionary<int, Value>();
        if (!IsIdle(handler, tested, stored) ||
            body.Instructions.Any(instruction => instruction.Operation == CilOperation.LoadLocalAddress && tested.Contains(Local(instruction))))
        {
            return null;
        }
        var read = Reads(body).Where(instruction => stored.ContainsKey(Local(instruction)) && !IsHandler(region, instruction.Offset)).ToArray();
        return read.All(instruction => Holds(region, instruction.Offset)) &&
            (read.Length == 0 || !body.ExceptionRegions.Any(outer =>
                outer.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter && Holds(outer, region.TryOffset)))
                ? new([.. tested], NullStores(graph, tested), Clears: read.Length != 0)
                : null;
    }

    private static ImmutableHashSet<int> NullStores(ControlFlowGraph graph, HashSet<int> locals) =>
        [.. graph.Blocks.SelectMany(block => block.Instructions.Where((instruction, index) =>
            index > 0 && instruction.Operation == CilOperation.StoreLocal && locals.Contains(Local(instruction)) &&
            block.Instructions[index - 1].Operation == CilOperation.LoadNull)).Select(static store => store.Offset)];

    // Goes the way the handler takes where all it tests are null, always ahead, and says whether it only tests and stores there.
    private static bool IsIdle(CilInstruction[] handler, HashSet<int> tested, Dictionary<int, Value> stored)
    {
        var stack = new Stack<Value>();
        for (var index = 0; ; index++)
        {
            var instruction = handler[index];
            switch (instruction.Operation)
            {
                case CilOperation.EndFinally:
                    return true;
                case CilOperation.LoadLocal:
                    stack.Push(stored.TryGetValue(Local(instruction), out var known) ? known : new(IsNull: true, Local(instruction)));
                    break;
                case CilOperation.LoadNull:
                    stack.Push(new(IsNull: true, Local: null));
                    break;
                case CilOperation.LoadInt32:
                    stack.Push(default);
                    break;
                case CilOperation.Duplicate:
                    stack.Push(stack.Peek());
                    break;
                case CilOperation.Pop:
                    stack.Pop();
                    break;
                case CilOperation.StoreLocal:
                    stored[Local(instruction)] = stack.Pop();
                    break;
                case CilOperation.LoadLocalAddress when handler[index + 1].Operation == CilOperation.InitializeObject:
                    stored[Local(instruction)] = default;
                    index++;
                    break;
                case CilOperation.IsInstance when stack.Peek().IsNull:
                    break;
                case CilOperation.Branch when Ahead(handler, index) is { } next:
                    index = next - 1;
                    break;
                case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse when stack.Peek().IsNull && Ahead(handler, index) is { } target:
                    // A test that skips nothing is left where the object it would dispose of is gone.
                    if (stack.Pop().Local is { } local && target > index + 1) tested.Add(local);
                    if (instruction.Operation == CilOperation.BranchIfFalse) index = target - 1;
                    break;
                default:
                    return false;
            }
        }
    }

    // Where the branch goes, if that is ahead of it.
    private static int? Ahead(CilInstruction[] handler, int branch) =>
        Array.FindIndex(handler, instruction => instruction.Offset >= ((CilOperand.BranchTarget)handler[branch].Operand).Offset) is var target && target > branch
            ? target
            : null;

    private static IEnumerable<CilInstruction> Reads(CilMethodBody body) => body.Instructions.Where((instruction, index) =>
        instruction.Operation == CilOperation.LoadLocal ||
        instruction.Operation == CilOperation.LoadLocalAddress && body.Instructions[index + 1].Operation != CilOperation.InitializeObject);

    private static bool IsHandler(CilExceptionRegion region, int offset) =>
        offset >= region.HandlerOffset && offset < region.HandlerOffset + region.HandlerLength;

    private static bool Holds(CilExceptionRegion region, int offset) => offset >= region.TryOffset && offset < region.TryOffset + region.TryLength;

    private static int Local(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;
}
