// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;

namespace NetWasm.Compiler.Analysis.Loops.Conditional.TopTested;

// start: tests of values the loop does not change; if (i >= end) leave; the element read, i = i + 1 and the condition in the
// order the source ran them; goto start: foreach over a list, once its enumerator is inlined, which tests the list's version
// and size and reads its array field at every element. Nothing the loop runs between changes any of them (the body reader
// takes no store and no call), so the vector loop reads the fields and makes the tests once.
//
// The body is given as if the counter's step came last. The loop's own code resumes at its start, so the counter is that of
// the first iteration the vector loop did not run and every local the start writes is written again.
//
// The code may lie in any order: a loop that goes back where its last test holds, as `while (i < end) { x = a[i]; i++; ... }`
// compiles, has its start at the bottom. Such a loop of a fixed, small number of iterations is ConstantTripLoopUnroller's.
internal sealed class TopTestedLoopReader(ILoopPathTracer paths, IInvariantFieldLoadsFactory fields, IIntCounterStepReader counterSteps, IFixedIterationCountReader counts)
    : IConditionalLoopReader
{
    private readonly ILoopPathTracer _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IInvariantFieldLoadsFactory _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IIntCounterStepReader _counterSteps = counterSteps ?? throw new ArgumentNullException(nameof(counterSteps));
    private readonly IFixedIterationCountReader _counts = counts ?? throw new ArgumentNullException(nameof(counts));

    public ConditionalLoop? Read(CilMethodBody method, BranchEntries entries, int jump, int nextLocal)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (_paths.Trace(method, entries, jump) is not { } steps) return null;
        var written = steps.Select(static step => step.Instruction).Where(static instruction => instruction.Operation == CilOperation.StoreLocal)
            .GroupBy(static store => ((CilOperand.Index)store.Operand).Value).ToDictionary(static group => group.Key, static group => group.Count());
        var fields = _fields.Create(method.Locals, nextLocal);
        var position = Copies(steps, written, out var copies);
        var (loads, tests) = (ImmutableArray.CreateBuilder<CilInstruction>(), ImmutableArray.CreateBuilder<CilInstruction>());
        var locals = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        while (true)
        {
            var test = position;
            while (test < steps.Count && !steps[test].Tests) test++;
            if (test == steps.Count || !steps[test].Exits) return null;
            var operands = Range(steps, position, test, copies);
            position = test + 1;
            if (operands is [{ Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var counter } }, .. var bound] && written.ContainsKey(counter))
            {
                if (!Ends(steps[test], out var unsigned) || !Unchanged(bound, written) || fields.Replace(bound) is not { Code.Length: > 0 } end) return null;
                Prepare(end, loads);
                // The array is read from its object after the count, for a loop too short to need it.
                var elements = ImmutableArray.CreateBuilder<CilInstruction>();
                if (Body(steps, position, counter, method.LocalSignatureTypes, copies, code => fields.Replace(code) is { } value ? Prepare(value, elements) : null)
                    is not { } body)
                {
                    return null;
                }
                var header = new ElementwiseLoopHeader(counter, body, [.. end.Code], [.. written.Keys]);
                // A search that the code runs into and then goes on from, as `Where` followed by `Take` does from each match to
                // the next, is a start of the loop behind it, which a loop of vectors would only hold up.
                if (entries.Written.Contains(jump) && steps.Count(step => Loads(step.Instruction, counter)) < entries.Loads[counter]) return null;
                return _counts.Read(method.Instructions, jump, header) is <= ConstantTripLoopUnroller.MaximumTrips
                    ? null
                    : new ConditionalLoop(Target(method.Instructions[jump]), header,
                        new LoopPreparation(loads.ToImmutable(), [.. elements, .. tests, .. unsigned ? NotNegative(counter) : []], locals.ToImmutable()));
            }
            if (!Unchanged(operands, written) || fields.Replace(operands) is not { } values || Leaving(steps[test]) is not { } leaving) return null;
            tests.AddRange(Prepare(values, loads));
            tests.Add(Instruction(leaving, LoopPreparation.Failure));
        }

        ImmutableArray<CilInstruction> Prepare(FieldLoadReplacement replacement, ImmutableArray<CilInstruction>.Builder preparation)
        {
            preparation.AddRange(replacement.Loads);
            locals.AddRange(replacement.Locals);
            return replacement.Code;
        }
    }

    private static int Target(CilInstruction jump) => ((CilOperand.BranchTarget)jump.Operand).Offset;

    private static bool Loads(CilInstruction instruction, int local) =>
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } } && loaded == local;

    // The copies of values the loop does not change that it starts with, x to y: y reads as x.
    private static int Copies(IReadOnlyList<LoopStep> steps, Dictionary<int, int> written, out Dictionary<int, CilInstruction> copies)
    {
        copies = [];
        var position = 0;
        while (position + 1 < steps.Count &&
            steps[position].Instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var source } } load && !written.ContainsKey(source) &&
            steps[position + 1].Instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var copy } } && written[copy] == 1)
        {
            copies.Add(copy, load);
            position += 2;
        }
        return position;
    }

    // The steps' instructions, reading the copies' sources.
    private static ImmutableArray<CilInstruction> Range(IReadOnlyList<LoopStep> steps, int first, int end, Dictionary<int, CilInstruction> copies) =>
        [.. steps.Skip(first).Take(end - first).Select(step => Source(step.Instruction, copies))];

    private static CilInstruction Source(CilInstruction instruction, Dictionary<int, CilInstruction> copies) =>
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } && copies.TryGetValue(local, out var source)
            ? source
            : instruction;

    private static bool Unchanged(ImmutableArray<CilInstruction> code, Dictionary<int, int> written) =>
        !code.Any(instruction => instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } && written.ContainsKey(local));

    // Whether the test leaves exactly when the counter is not below the bound. As unsigned numbers, a negative counter is not.
    private static bool Ends(LoopStep test, out bool unsigned)
    {
        unsigned = test.Instruction.Operation is CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanUnsigned;
        return test.Taken
            ? test.Instruction.Operation is CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned
            : test.Instruction.Operation is CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanSigned;
    }

    private static CilInstruction[] NotNegative(int counter) =>
    [
        Instruction(CilOperation.LoadLocal, new CilOperand.Index(counter)),
        Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        Instruction(CilOperation.BranchIfLessThanSigned, LoopPreparation.Failure),
    ];

    // The branch taken where the test leaves the loop, for the tests of equality and of a value.
    private static CilOperation? Leaving(LoopStep test) => (test.Instruction.Operation, test.Taken) switch
    {
        (CilOperation.BranchIfEqual, true) or (CilOperation.BranchIfNotEqual, false) => CilOperation.BranchIfEqual,
        (CilOperation.BranchIfEqual, false) or (CilOperation.BranchIfNotEqual, true) => CilOperation.BranchIfNotEqual,
        (CilOperation.BranchIfTrue, true) or (CilOperation.BranchIfFalse, false) => CilOperation.BranchIfTrue,
        (CilOperation.BranchIfTrue, false) or (CilOperation.BranchIfFalse, true) => CilOperation.BranchIfFalse,
        _ => null,
    };

    // The rest of the path as a bottom-tested loop's body: the step comes out, and the condition branches to where it was or,
    // when its match is what the branch takes out of the loop, past it. Null when the step is not i = i + 1, once in every
    // iteration, with the counter read only before it. A body with more after an exit is one the guard finder takes for no
    // search, and the body reader for no fold.
    private CilInstruction[]? Body(IReadOnlyList<LoopStep> steps, int first, int counter, ImmutableArray<CliTypeIdentity> types,
        Dictionary<int, CilInstruction> copies, Func<ImmutableArray<CilInstruction>, ImmutableArray<CilInstruction>?> load)
    {
        var path = steps.Select(static step => step.Instruction).ToArray();
        var body = new List<CilInstruction>();
        var stepped = false;
        for (var position = first; position < steps.Count; position++)
        {
            var instruction = Source(steps[position].Instruction, copies);
            var reads = instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } && local == counter;
            if (reads && _counterSteps.Read(path.AsSpan(position), types) == counter)
            {
                if (stepped) return null;
                stepped = true;
                position += 3;
                continue;
            }
            if (reads && stepped) return null;
            if (steps[position].Tests)
            {
                // Its other way goes back without the step, to the same element for good.
                if (!stepped && !steps[position].Exits) return null;
                // The offsets are given below; a match that leaves on the branch not taken returns.
                var outside = steps[position] is { Exits: true, Taken: true };
                body.Add(Instruction(instruction.Operation, new CilOperand.BranchTarget(outside ? int.MaxValue : -1)));
                if (!steps[position].Exits || outside) continue;
                body.Add(Instruction(CilOperation.Return, new CilOperand.None()));
                continue;
            }
            if (position + 1 < steps.Count && steps[position + 1].Instruction.Operation == CilOperation.LoadField)
            {
                if (load([instruction, steps[position + 1].Instruction]) is not [var loaded]) return null;
                body.Add(loaded);
                position++;
                continue;
            }
            body.Add(instruction);
        }
        return stepped
            ? [.. body.Select((instruction, index) => instruction with
            {
                Offset = index,
                NextOffset = index + 1,
                Operand = instruction.Operand is CilOperand.BranchTarget { Offset: -1 } ? new CilOperand.BranchTarget(body.Count) : instruction.Operand,
            })]
            : null;
    }
}
