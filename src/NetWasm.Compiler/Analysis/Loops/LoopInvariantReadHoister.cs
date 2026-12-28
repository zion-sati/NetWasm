// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.DelegateTargets;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A loop that reads memory its iterations cannot change, such as the bound of `i < InnerIterationCount` or
// `myClass1 is IMyInterface1` over a static, reads it once ahead of its entry jump into a new local and reads the local
// instead. Cranelift moves pure arithmetic out of loops but no memory read, as a store or a trap may come between.
//
// A value moves when it is a run of instructions that reads a static field or a slot's field (`ldloc s; ldfld f`), or
// tests a type with isinst, from constants, slots the loop never writes and whose address the method never takes, and
// such reads, combined by operations that cannot throw: isinst, comparisons, integer arithmetic of one kind other than
// division and checked arithmetic, and integer conversions. Nothing in the loop may change a field it reads
// (IFieldLoadEffects, the rules FieldLoadReuser keeps reads by), but an instruction every path from which leaves the
// loop, such as a guard's `throw new X()`, changes nothing the loop reads again. An identical run moves once.
//
// Reading ahead of the loop must be observably the same as reading inside it, even when the loop runs no iteration:
// - a run in the test the entry jump goes to, after nothing in the test that can throw or run code, runs first on
//   every entry anyway, so it may throw (a null receiver) or run a type initializer, in the same exception regions;
//   so does a run at the start of the body of a loop whose test passes on entry (`for (k = 1; k <= 400; k++)`: a
//   constant stored to the counter just before the entry jump, compared with a constant), after nothing in the body
//   that can throw or run code, as the first iteration runs it first;
// - any other run in the loop reads only statics of types an earlier moved read initialized and fields of slots
//   declared as the field's type (`this` as its method's type) that an earlier moved read of one of their fields found
//   not null, in this loop or one around it, or that hold an object from the method's entry on (IEntryObjectSlotReader), so it can neither throw nor run code; it moves only when every iteration
//   that goes on runs it (outside branch arms and handlers), as a value an iteration may not need would hold a
//   register through the loop;
// - a moved read that may run a type initializer comes before every moved field read, as the initializer may store to
//   the field, and a loop that reads a static of a type no moved read initialized keeps every field read.
// Loops are Roslyn's: a jump to the test, the body, then the test ending in the backward branch, which must be the
// loop's only way in.
internal sealed class LoopInvariantReadHoister(
    IFieldLoadEffectsFactory effects,
    IMethodBranchLayoutReader layouts,
    IRoslynLoopFinder loops,
    IHandlerInstructionFinder handlers,
    ISkippableLoopInstructionFinder skippable,
    ILoopReadEffectSummarizer summarizer,
    IInvariantReadRunFinder runs,
    IHoistableReadSelector selector,
    ISlotDeclaredTypeReader slots,
    IAddressTakenVariableFinder addressTaken,
    IEntryObjectSlotReader entryObjects,
    bool enabled) : ILoopInvariantExpressionHoister
{
    private readonly IFieldLoadEffectsFactory _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRoslynLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IHandlerInstructionFinder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
    private readonly ISkippableLoopInstructionFinder _skippable = skippable ?? throw new ArgumentNullException(nameof(skippable));
    private readonly ILoopReadEffectSummarizer _summarizer = summarizer ?? throw new ArgumentNullException(nameof(summarizer));
    private readonly IInvariantReadRunFinder _runs = runs ?? throw new ArgumentNullException(nameof(runs));
    private readonly IHoistableReadSelector _selector = selector ?? throw new ArgumentNullException(nameof(selector));
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));
    private readonly IEntryObjectSlotReader _entryObjects = entryObjects ?? throw new ArgumentNullException(nameof(entryObjects));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!enabled || !instructions.Any(static instruction => instruction.Operation == CilOperation.Branch) ||
            !instructions.Any(static instruction =>
                instruction.Operation is CilOperation.LoadField or CilOperation.LoadStaticField or CilOperation.IsInstance or
                    CilOperation.LoadArrayElementReference or CilOperation.LoadArrayElement))
        {
            return body;
        }

        var method = new ReadHoistingMethod(body, _layouts.Read(body), _effects.Create(body), _handlers.Find(body),
            _addressTaken.Find(instructions), _skippable, _slots);
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        List<CilInstruction>[]? replacements = null;
        var depth = 0;
        // The runs already moved ahead of an enclosing loop, by their first instruction's index.
        var claimed = new Dictionary<int, InvariantRun>();
        // The loops that moved runs and the facts their moved reads proved, innermost last: a slot that a moved read
        // found not null stays so in the loop, which never writes it, and a type a moved read initialized stays so.
        var enclosing = new Stack<(int End, HoistedReadFacts Facts)>();
        var known = HoistedReadFacts.None with { NonNull = _entryObjects.Read(body) };
        foreach (var loop in _loops.Find(method.Layout))
        {
            while (enclosing.TryPeek(out var outer) && outer.End < loop.Jump) enclosing.Pop();
            var inherited = enclosing.TryPeek(out var parent) ? parent.Facts : known;
            var runs = Hoisted(method, loop, claimed, inherited);
            if (runs.Count == 0) continue;
            enclosing.Push((loop.End, inherited.With(runs)));

            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            var prefix = new List<CilInstruction>();
            // Each run moved ahead of this loop, to its local; runs of the same instructions share one.
            var moved = new Dictionary<(int Start, int End), int>(method.SameRuns);
            foreach (var run in runs)
            {
                if (!moved.TryGetValue((run.Start, run.End), out var local))
                {
                    locals.Add(run.Type!.StackKind);
                    localTypes.Add(run.Type);
                    local = locals.Count - 1;
                    // A run an enclosing loop moved is read from its local there, which this run's copy runs after.
                    for (var index = run.Start; index <= run.End; index++)
                    {
                        foreach (var copied in replacements[index])
                        {
                            prefix.Add(new CilInstruction(0, 1, copied.Operation, copied.Operand) { SequencePointOffset = instructions[index].LineOffset });
                        }
                    }
                    prefix.Add(new CilInstruction(0, 1, CilOperation.StoreLocal, new CilOperand.Index(local)));
                    moved.Add((run.Start, run.End), local);
                    depth = Math.Max(depth, run.Height);
                }
                for (var index = run.Start; index <= run.End; index++) replacements[index] = [];
                // The first instruction keeps its offset, so a branch to it still lands.
                replacements[run.Start] = [new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(local))];
                claimed[run.Start] = run;
            }
            replacements[loop.Jump] = [.. prefix, .. replacements[loop.Jump]];
        }
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with
            {
                // The copies run on whatever the entry jump has on the stack.
                MaxStack = body.MaxStack + depth,
                Locals = locals.ToImmutable(),
                LocalSignatureTypes = localTypes.ToImmutable(),
            };
    }

    // The runs of one loop to compute ahead of its entry jump, in the order they run there.
    private List<InvariantRun> Hoisted(ReadHoistingMethod method, RoslynLoop loop, Dictionary<int, InvariantRun> claimed,
        HoistedReadFacts inherited)
    {
        var effects = _summarizer.Summarize(method, loop);
        return _runs.Find(method, loop, effects, claimed) is { Count: > 0 } candidates
            ? _selector.Select(method, loop, candidates, effects, inherited)
            : [];
    }

    // Two runs are equal when their instructions' operations and operands are.
    // Whether two spans of a body's instructions are the same instructions, operation and operand.
    internal sealed class SameInstructions(ImmutableArray<CilInstruction> instructions) : IEqualityComparer<(int Start, int End)>
    {
        public bool Equals((int Start, int End) left, (int Start, int End) right) =>
            left.End - left.Start == right.End - right.Start &&
            Enumerable.Range(0, left.End - left.Start + 1).All(offset =>
                instructions[left.Start + offset].Operation == instructions[right.Start + offset].Operation &&
                object.Equals(instructions[left.Start + offset].Operand, instructions[right.Start + offset].Operand));

        public int GetHashCode((int Start, int End) run)
        {
            var hash = new HashCode();
            for (var index = run.Start; index <= run.End; index++)
            {
                hash.Add(instructions[index].Operation);
                hash.Add(instructions[index].Operand);
            }
            return hash.ToHashCode();
        }
    }
}
