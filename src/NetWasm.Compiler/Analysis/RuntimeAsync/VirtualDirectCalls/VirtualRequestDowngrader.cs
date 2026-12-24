// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;

// A call that keeps no request: the request becomes a nop, and the await the lowering wrote for both paths becomes
// the await of the returned task (IsCompletedAt, SuspendOn, GetResultAt, through the task's address as the lowering
// passes it). A body a reduction rewrote is not optimized again, so these stay calls. An await not found as the
// lowering wrote it keeps the sequence for both paths, which serves a task too.
internal sealed class VirtualRequestDowngrader(IAwaitHelperSiblingFinder siblings) : IVirtualRequestDowngrader
{
    private readonly IAwaitHelperSiblingFinder _siblings = siblings ?? throw new ArgumentNullException(nameof(siblings));

    public CilMethodBody Downgrade(CilMethodBody body, IReadOnlySet<int> requests)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(requests);
        var instructions = body.Instructions;
        var replacements = instructions.Select(instruction => new List<CilInstruction> { instruction }).ToArray();
        CilInstruction Nop(CilInstruction instruction) =>
            instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        CilInstruction Call(CilInstruction instruction, MethodInstanceModel method) =>
            instruction with { Operand = new CilOperand.MethodInstance(method) };
        // Each await's helpers come before the next request, so each search stops there: the searches cover disjoint
        // ranges of the body.
        var allRequests = Enumerable.Range(0, instructions.Length)
            .Where(index => RuntimeAsyncVirtualRequest.Is(instructions[index]))
            .ToArray();
        for (var position = 0; position < allRequests.Length; position++)
        {
            var request = allRequests[position];
            if (!requests.Contains(request)) continue;
            var limit = position + 1 < allRequests.Length ? allRequests[position + 1] : instructions.Length;
            replacements[request] = [Nop(instructions[request])];
            var done = Next(instructions, request, limit, "VirtualDone");
            var suspend = done < 0 ? -1 : Next(instructions, done, limit, "SuspendVirtual", "SuspendVirtualAnywhere");
            var resumed = suspend < 0 ? -1 : Next(instructions, suspend, limit, "VirtualResumed");
            var result = resumed < 0 ? -1 : Next(instructions, resumed, limit, "VirtualResult", "VirtualVoid");
            if (result < 0 ||
                instructions[done - 1] is not { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index temporary } ||
                instructions[resumed - 1] is not { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index resumedLocal } ||
                resumedLocal.Value != temporary.Value)
            {
                continue;
            }
            var awaitHelper = Helper(instructions[done]);
            replacements[done] = [Call(instructions[done], _siblings.Find(awaitHelper, "IsCompletedAt"))];
            if (Helper(instructions[suspend]).Definition.Name == "SuspendVirtual")
                replacements[suspend] = [Call(instructions[suspend], _siblings.Find(Helper(instructions[suspend]), "SuspendOn"))];
            replacements[resumed - 1] = [Nop(instructions[resumed - 1])];
            replacements[resumed] = [Nop(instructions[resumed])];
            replacements[result] =
            [
                instructions[result] with { Operation = CilOperation.LoadLocalAddress, Operand = temporary },
                Call(instructions[result], _siblings.Find(awaitHelper, "GetResultAt")),
            ];
        }
        return RenumberedInstructions.Splice(body, replacements);
    }

    // The first call after `from` and before `limit` of a RuntimeAsync helper with one of the names, or -1.
    private static int Next(ImmutableArray<CilInstruction> instructions, int from, int limit, params string[] names)
    {
        for (var index = from + 1; index < limit; index++)
        {
            if (names.Any(name => RuntimeAsyncVirtualRequest.IsRuntimeAsyncCall(instructions[index], name))) return index;
        }
        return -1;
    }

    private static MethodInstanceModel Helper(CilInstruction call) => ((CilOperand.MethodInstance)call.Operand).Value;
}
