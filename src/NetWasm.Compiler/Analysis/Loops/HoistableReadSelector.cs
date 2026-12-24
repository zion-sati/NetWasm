// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IHoistableReadSelector
{
    // The candidate runs of one loop to compute ahead of its entry jump, in the order they run there.
    List<InvariantRun> Select(ReadHoistingMethod method, RoslynLoop loop, List<InvariantRun> candidates, LoopReadEffects effects,
        HoistedReadFacts inherited);
}

// The test's runs first, as the test runs first on every entry, then the body's, each region's in the order they run
// in it (the finder finds them in the order their values are used), so the moved reads keep their order and each
// reading of a region goes on from the last. A run the anticipation proves runs
// first on every entry, in the test or, in a loop whose test passes on entry, at the start of the body, moves unless a
// type initializer it may run comes after a field or element read; any other run moves only from the body, when it
// initializes nothing, reads no array element (an index may be out of bounds whatever is known of the array), each of
// its receivers is known not null and declared as its field's type, and every iteration that goes on runs it. A
// static access the moved reads did not initialize may run an initializer that stores to any field or element, so
// then no field or element read moves. Where a run that reads an element may not move, its operands may, as runs of
// their own.
internal sealed class HoistableReadSelector(IAnticipatedReadProver anticipation, ILoopEntryProver entry, IFieldRepository fields)
    : IHoistableReadSelector
{
    private readonly IAnticipatedReadProver _anticipation = anticipation ?? throw new ArgumentNullException(nameof(anticipation));
    private readonly ILoopEntryProver _entry = entry ?? throw new ArgumentNullException(nameof(entry));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public List<InvariantRun> Select(ReadHoistingMethod method, RoslynLoop loop, List<InvariantRun> candidates, LoopReadEffects effects,
        HoistedReadFacts inherited)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(inherited);
        var ordered = candidates.Where(run => run.Start >= loop.Condition).OrderBy(static run => run.Start)
            .Concat(candidates.Where(run => run.Start < loop.Condition).OrderBy(static run => run.Start));
        var initialized = new HashSet<string>(inherited.Initialized);
        var nonNull = new HashSet<Slot>(inherited.NonNull);
        var hoisted = new List<InvariantRun>();
        // The test and the body read so far and the moved runs, and whether one reads a field or an element. The body's
        // start runs first in every iteration, so on entry too once the test passes then.
        var progress = new AnticipationProgress(loop.Condition);
        var bodyProgress = new AnticipationProgress(loop.Jump + 1);
        bool? entered = null;
        var readsFields = false;
        foreach (var run in ordered) Consider(run);
        // A static access the moved reads did not initialize may run an initializer that stores to any field.
        if (!effects.StaticTypes.All(initialized.Contains))
        {
            hoisted.RemoveAll(static run => run.ReadsFields || run.ReadsElements);
        }
        return hoisted;

        // A run that may not move, but reads an element: its operands may, in the order they run.
        void Fallback(InvariantRun run)
        {
            if (!run.ReadsElements) return;
            foreach (var operand in run.Operands.Where(static operand => operand.Worth)) Consider(operand);
        }

        void Consider(InvariantRun run)
        {
            var initializes = run.Statics.Any(type => !initialized.Contains(type));
            if (run.Start >= loop.Condition
                ? _anticipation.Proves(method.Layout, loop, run.Start, progress)
                : (entered ??= _entry.Enters(method.Body, method.Layout, loop)) &&
                    _anticipation.Proves(method.Layout, loop, run.Start, bodyProgress))
            {
                // A type initializer it may run may store to a field read before it, in this run or an earlier one.
                if (initializes && !InitializersRunBeforeReads(method, run, initialized, readsFields))
                {
                    Fallback(run);
                    return;
                }
            }
            else if (run.Start >= loop.Condition || initializes || run.ReadsElements || !run.Typed ||
                !run.Receivers.All(nonNull.Contains) || method.Rare(loop, run.Start))
            {
                Fallback(run);
                return;
            }
            hoisted.Add(run);
            progress.Move(run.Start, run.End);
            bodyProgress.Move(run.Start, run.End);
            readsFields |= run.ReadsFields || run.ReadsElements;
            initialized.UnionWith(run.Statics);
            // A field read that did not throw found its slot not null; a value-type slot cannot be.
            nonNull.UnionWith(run.Receivers);
        }
    }

    // Whether each static read of a type no earlier read initialized comes before every other field or element read, in
    // the run and in the runs moved ahead of it.
    private bool InitializersRunBeforeReads(ReadHoistingMethod method, InvariantRun run, HashSet<string> initialized, bool readBefore)
    {
        var known = new HashSet<string>(initialized);
        for (var index = run.Start; index <= run.End; index++)
        {
            var instruction = method.Instructions[index];
            if (instruction.Operation == CilOperation.LoadStaticField &&
                FieldOperand.Describe(instruction.Operand, _fields) is { DeclaringType: var type } && known.Add(type) && readBefore)
            {
                return false;
            }
            readBefore |= instruction.Operation is CilOperation.LoadField or CilOperation.LoadStaticField or
                CilOperation.LoadArrayElementReference or CilOperation.LoadArrayElement;
        }
        return true;
    }
}
