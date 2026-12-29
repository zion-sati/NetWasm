// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// The local whose null makes the handler do nothing, or only clear locals nothing outside the region reads. The region
// itself could read those if the method caught the exception and came back.
internal sealed class NullHandlerReader : IIdleHandlerReader
{
    public IdleHandler? Read(ControlFlowGraph graph, CilExceptionRegion region)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(region);
        var handler = graph.MethodBody.Instructions.Where(instruction => IsHandler(region, instruction.Offset) && instruction.Operation != CilOperation.Nop).ToArray();
        return handler is [{ Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } },
        { Operation: CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget { Offset: var target } }, ..] &&
            Cleared([.. handler.SkipWhile(instruction => instruction.Offset < target)]) is { } cleared &&
            !graph.MethodBody.Instructions.Any(instruction => instruction.Operation == CilOperation.LoadLocalAddress && IsOf(instruction, local)) &&
            !ReadsOutside(graph.MethodBody, region, cleared) &&
            (cleared.Count == 0 || !graph.MethodBody.ExceptionRegions.Any(outer =>
                outer.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter && Holds(outer, region.TryOffset)))
                ? new(local, NullStores(graph, local), Clears: cleared.Count != 0)
                : null;
    }

    private static ImmutableHashSet<int> NullStores(ControlFlowGraph graph, int local) =>
        [.. graph.Blocks.SelectMany(block => block.Instructions.Where((instruction, index) =>
            index > 0 && instruction.Operation == CilOperation.StoreLocal && IsOf(instruction, local) &&
            block.Instructions[index - 1].Operation == CilOperation.LoadNull)).Select(static store => store.Offset)];

    // The locals code clears that does only that before the handler ends, or null.
    private static HashSet<int>? Cleared(CilInstruction[] code)
    {
        var cleared = new HashSet<int>();
        var index = 0;
        while (index + 1 < code.Length && Cleared(code[index], code[index + 1]) is { } local)
        {
            cleared.Add(local);
            index += 2;
        }
        return index < code.Length && code[index].Operation == CilOperation.EndFinally ? cleared : null;
    }

    private static int? Cleared(CilInstruction first, CilInstruction second) => (first.Operation, second.Operation) switch
    {
        (CilOperation.LoadLocalAddress, CilOperation.InitializeObject) => ((CilOperand.Index)first.Operand).Value,
        (CilOperation.LoadNull or CilOperation.LoadInt32, CilOperation.StoreLocal) => ((CilOperand.Index)second.Operand).Value,
        _ => null,
    };

    private static bool ReadsOutside(CilMethodBody body, CilExceptionRegion region, HashSet<int> locals) =>
        body.Instructions.Where((instruction, index) => instruction.Operation == CilOperation.LoadLocal ||
                instruction.Operation == CilOperation.LoadLocalAddress && body.Instructions[index + 1].Operation != CilOperation.InitializeObject)
            .Any(instruction => locals.Contains(((CilOperand.Index)instruction.Operand).Value) && !IsIn(region, instruction.Offset));

    private static bool IsIn(CilExceptionRegion region, int offset) => Holds(region, offset) || IsHandler(region, offset);

    private static bool IsHandler(CilExceptionRegion region, int offset) =>
        offset >= region.HandlerOffset && offset < region.HandlerOffset + region.HandlerLength;

    private static bool Holds(CilExceptionRegion region, int offset) => offset >= region.TryOffset && offset < region.TryOffset + region.TryLength;

    private static bool IsOf(CilInstruction instruction, int local) => ((CilOperand.Index)instruction.Operand).Value == local;
}
