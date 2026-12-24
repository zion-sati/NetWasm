// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

// In place of the jump into the loop: the tests, the copy's counter set to the loop's, a jump to the copy's
// condition, the copy, a jump past the loop, the copy's ways out to exits that read the counter, and the original
// jump, where a failed test lands. The copy counts with a counter of its own, so each loop keeps one initialization
// and one update of its counter, as the array passes after this one require of a counted loop, and hands it back to
// the loop's counter on its way to an exit in live, where the counter is read before it is written; a counter the
// loop initializes to a constant just before its jump, when nothing else enters the loop, starts the copy's at that
// constant too.
internal sealed class ByRefVersionWriter(
    IByRefTestWriter tests,
    IByRefLoopCopyWriter copies,
    ILoopVersionFallback fallback,
    ICounterInitialValueReader initialValues) : IByRefVersionWriter
{
    private readonly IByRefTestWriter _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IByRefLoopCopyWriter _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly ILoopVersionFallback _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
    private readonly ICounterInitialValueReader _initialValues = initialValues ?? throw new ArgumentNullException(nameof(initialValues));

    public List<CilInstruction> Write(
        CilMethodBody body,
        ByRefCandidate candidate,
        int copyCounter,
        HashSet<int> live,
        Dictionary<int, int> indices,
        HashSet<int> targets)
    {
        var (head, _, _, loopCondition, entries, _, _) = candidate;
        var counter = loopCondition.Counter;
        var instructions = body.Instructions;
        var list = new List<CilInstruction>();
        var failure = new CilOperand.BranchTarget(int.MinValue);
        void Add(CilOperation operation, CilOperand operand) => list.Add(ByRefInstructions.Instruction(operation, operand));

        _tests.Write(list, body, candidate, failure);
        // The branches to the original loop are all among what is written so far.
        var tested = list.Count;

        if (entries.Count == 0 && _initialValues.Read(instructions, head - 1, counter, targets) is { } initial)
        {
            Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(initial));
        }
        else
        {
            Add(CilOperation.LoadLocal, new CilOperand.Index(counter));
        }
        Add(CilOperation.StoreLocal, new CilOperand.Index(copyCounter));

        _copies.Write(list, body, candidate, copyCounter, live, indices);

        // A failed test runs the original loop, or what the fallback runs in its place (the method's twin).
        var original = list.Count;
        var fallback = _fallback.Fallback(body, head - 1, entries);
        if (fallback.IsEmpty) list.Add(instructions[head - 1]);
        else list.AddRange(fallback);
        for (var index = 0; index < tested; index++)
        {
            if (list[index].Operand == failure) list[index] = list[index] with { Operand = RenumberedInstructions.Local(original) };
        }
        return list;
    }
}
