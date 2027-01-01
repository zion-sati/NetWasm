// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FallingIndexes;

// `for (i = n - k; i >= m; i -= c)` with m at least 0, k and c at least 1: `(uint)i < (uint)n` holds wherever the body tests it,
// as a span's indexer does, so the test and the throw past it go. The body runs only with i at least 0, and i starts at n - k and
// falls. A negative n is above every such i as an unsigned number, whether or not n - k wrapped; any other n is above n - k. The
// loop is entered at its condition alone and writes i once and n nowhere, and nothing takes the address of either. A handler
// could write them from outside the loop, so a method with protected regions stays as it is.
internal sealed class FallingIndexCheckRewriter(
    IMethodBranchLayoutReader layouts,
    IRoslynLoopFinder loops,
    IByRefLoopConditionReader conditions,
    IFallingIndexStartReader starts,
    IAddressTakenVariableFinder addressTaken,
    IMethodRewriteRule cutOff) : IMethodRewriteRule
{
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRoslynLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IByRefLoopConditionReader _conditions = conditions ?? throw new ArgumentNullException(nameof(conditions));
    private readonly IFallingIndexStartReader _starts = starts ?? throw new ArgumentNullException(nameof(starts));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));
    private readonly IMethodRewriteRule _cutOff = cutOff ?? throw new ArgumentNullException(nameof(cutOff));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.ExceptionRegions.IsEmpty || !body.Instructions.Any(IsCheck)) return body;
        var layout = _layouts.Read(body);
        var exposed = _addressTaken.Find(body.Instructions);
        var landings = layout.Sources.Keys.Select(index => body.Instructions[index].Offset).ToHashSet();
        var code = body.Instructions.ToBuilder();
        var changed = false;
        foreach (var loop in _loops.Find(layout))
        {
            var head = loop.Jump + 1;
            if (_conditions.Read(new ByRefLoop(body, head, loop.Condition, loop.End, landings)) is not { } condition ||
                !KeepsAboveZero(condition) ||
                _starts.Read(layout, loop.Jump, condition.Counter) is not { } length ||
                exposed.Contains((false, condition.Counter)) || exposed.Contains((false, length)) ||
                Stores(body.Instructions, loop, condition.Counter) != 1 || Stores(body.Instructions, loop, length) != 0)
            {
                continue;
            }
            foreach (var (index, test, check) in Checks(layout, condition, length))
            {
                code[index] = Nop(code[index]);
                code[test] = Nop(code[test]);
                code[check] = code[check].Operation == CilOperation.BranchIfLessThanUnsigned
                    ? code[check] with { Operation = CilOperation.Branch }
                    : Nop(code[check]);
                changed = true;
            }
        }
        return changed ? _cutOff.Rewrite(body with { Instructions = code.ToImmutable() }) : body;
    }

    private static bool KeepsAboveZero(ByRefLoopCondition condition) =>
        condition.LowestBase.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray() is
        [{ Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= 0 } }] && condition.LowestOffset >= 0;

    private static int Stores(ImmutableArray<CilInstruction> code, RoslynLoop loop, int local) =>
        Enumerable.Range(loop.Jump, loop.End - loop.Jump).Count(index =>
            code[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored } && stored.Value == local);

    // The tests of the index against the length in the part of the body that sees the index the condition tested, each entered
    // only at its first load.
    private static IEnumerable<(int Index, int Length, int Check)> Checks(MethodBranchLayout layout, ByRefLoopCondition condition, int length)
    {
        var code = layout.Instructions;
        var sequence = new InstructionSequence(code);
        for (var check = condition.ReadsFrom; check < condition.ReadsTo; check++)
        {
            if (!IsCheck(code[check])) continue;
            var right = sequence.Previous(check, condition.ReadsFrom);
            var left = right < condition.ReadsFrom ? right : sequence.Previous(right, condition.ReadsFrom);
            if (left >= condition.ReadsFrom && Loads(code[left], condition.Counter) && Loads(code[right], length) &&
                !Enumerable.Range(left + 1, check - left).Any(layout.Sources.ContainsKey))
            {
                yield return (left, right, check);
            }
        }
    }

    private static bool Loads(CilInstruction instruction, int local) =>
        instruction.Operation == CilOperation.LoadLocal && ((CilOperand.Index)instruction.Operand).Value == local;

    private static bool IsCheck(CilInstruction instruction) =>
        instruction.Operation is CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned;

    private static CilInstruction Nop(CilInstruction instruction) => instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
}
