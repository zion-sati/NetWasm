// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.NonNullBlocks;

internal sealed class NonNullSlotFinder : INonNullSlotFinder
{
    public NonNullSlots Find(CilMethodBody body) => new(Unfollowed(body), NonNullArguments(body));

    // The arguments no caller passes null (CilMethodBody.NonNullArguments) that the method never stores or takes the
    // address of, which hold what every caller passed everywhere in it.
    private static HashSet<int> NonNullArguments(CilMethodBody body)
    {
        var arguments = body.NonNullArguments.ToHashSet();
        if (arguments.Count == 0) return arguments;
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operation is CilOperation.StoreArgument or CilOperation.LoadArgumentAddress)
            {
                arguments.Remove(((CilOperand.Index)instruction.Operand).Value);
            }
        }
        return arguments;
    }

    // The variables not followed: those whose address the body takes, and those a finally or fault handler stores. The
    // handlers are swept in offset order beside the instructions.
    private static HashSet<int> Unfollowed(CilMethodBody body)
    {
        var unfollowed = new HashSet<int>();
        var handlers = body.ExceptionRegions.Where(static region => region.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault)
            .ToArray();
        if (handlers.Length == 0)
        {
            foreach (var instruction in body.Instructions)
            {
                if (Address(body, instruction) is { } addressed) unfollowed.Add(addressed);
            }
            return unfollowed;
        }
        var starts = handlers.Select(static region => region.HandlerOffset).Order().ToArray();
        var ends = handlers.Select(static region => region.HandlerOffset + region.HandlerLength).Order().ToArray();
        var (started, ended) = (0, 0);
        foreach (var instruction in body.Instructions.OrderBy(static instruction => instruction.Offset))
        {
            while (started < starts.Length && starts[started] <= instruction.Offset) started++;
            while (ended < ends.Length && ends[ended] <= instruction.Offset) ended++;
            if (Address(body, instruction) is { } addressed) unfollowed.Add(addressed);
            else if (started > ended &&
                BlockLocalValues<bool>.VariableAccess(instruction, body.Locals.Length) is { Stores: true, Variable: var stored })
            {
                unfollowed.Add(stored);
            }
        }
        return unfollowed;
    }

    private static int? Address(CilMethodBody body, CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } => local,
        { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var argument } } => body.Locals.Length + argument,
        _ => null,
    };
}
