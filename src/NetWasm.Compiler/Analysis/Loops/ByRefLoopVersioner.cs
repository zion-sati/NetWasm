// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IByRefLoopVersioner
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// An access through a managed address throws NullReferenceException where its address is 0, so a span loop checks
// each element's address, two instructions per access (a string hash over a span 35% more than without them, an in-place
// prefix sum 87%). A loop entered at its condition, whose counter i (an int or native int local nothing takes the address
// of) it writes once, and whose condition and update a condition reader proves keep the reads' counter values in a range
// (`i < bound` with `i += c` before it, `bound - i >= m` as upstream's unrolled searches count what is left, or
// `i >= m` with `i -= c` as the body's first statement as they count it down, with bounds of constants and locals and
// arguments the loop does not write), reads Unsafe.Add(ref r, i + k), with r a reference the loop does not write, only
// between r's elements lowest + kmin and highest + kmax, where kmin and kmax are the reads' least and greatest k. Ahead
// of the loop a test of that run for each reference and element type (NonZeroAddressRange: the first not 0, the last not
// past the top of the address space, lowest + kmin not negative and, where the index is sign-extended, highest + kmax
// not past int.MaxValue), with the condition's own test (a rising counter's wrap, what is left computed without
// wrapping), picks a copy of the loop whose reads NonZeroAddress marks, so their accesses need no check; where a test
// fails the loop runs as it was and throws where O0 does. The copy is the loop instruction for instruction but for the
// marks, so every level matches O0. It runs before address induction, which then moves both loops' reads onto references
// of their own and keeps the marks. Loops entered only at their condition and within the array versioner's copy budget,
// nops aside; methods with protected regions are left alone, as the null-check proof leaves them. A loop holding loops
// is versioned only where its failed test runs the method's twin (the speed presets), so its copy replaces the nest in
// the function, and only with each loop it holds wholly where its reads see its counter's range, so the counter moves
// once per iteration: an inner loop versioned on its own there tests on every outer iteration, so where its test reads
// only what the outer loop leaves alone and its counter starts at a constant, its reads ride along with the outer
// loop's, tested once ahead of the nest (IndexOfAny's search of each element among the values).
internal sealed class ByRefLoopVersioner(
    IRuntimeIntrinsicRegistry intrinsics,
    IVectorLoopMethodResolver methods,
    IByRefLoopConditionReader conditions,
    ILoopVersionFallback fallback,
    bool enabled) : IByRefLoopVersioner
{
    // The deepest the tests stack values, past what the bound needs.
    private const int TestStack = 6;

    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IByRefLoopConditionReader _conditions = conditions ?? throw new ArgumentNullException(nameof(conditions));
    private readonly ILoopVersionFallback _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));

    // A read of base plus the counter and Offset, or, where Constant, of base plus Offset alone (data[50] in a loop over
    // data): Base loads the reference, Add is the call and Conversion, if any, the conversion of the index just before
    // it.
    private sealed record Read(int Base, int Add, int? Conversion, int Offset, bool Constant = false);

    // A loop to version: what its condition and update prove about its counter, and Entries, the branches from outside
    // that reach its condition other than the jump just before its head.
    private sealed record Candidate(
        int Head, int Condition, int Back, ByRefLoopCondition Counter, List<int> Entries, List<Read> Reads, List<Inner> Inners);

    // An inner loop's reads tested ahead of the loop holding it: its counter starts at Initial on every entry, so its
    // range's loads of the counter are that constant, and the rest of its range is what the outer loop leaves alone.
    private sealed record Inner(ByRefLoopCondition Counter, List<Read> Reads, int Initial);

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!enabled || !body.ExceptionRegions.IsEmpty ||
            !instructions.Any(instruction => Intrinsic(instruction) == RuntimeIntrinsic.UnsafeAdd))
        {
            return body;
        }
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        var targets = instructions
            .Select(static instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>()
            .Select(static target => target.Offset)
            .ToHashSet();
        var addressed = instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            .Select(static instruction => (instruction.Operation == CilOperation.LoadArgumentAddress, ((CilOperand.Index)instruction.Operand).Value))
            .ToHashSet();
        // Every branch by its target, so a loop finds the branches into it without scanning the body.
        var branches = Enumerable.Range(0, instructions.Length)
            .Where(index => instructions[index].Operand is CilOperand.BranchTarget)
            .Select(index => (Target: indices[((CilOperand.BranchTarget)instructions[index].Operand).Offset], Source: index))
            .OrderBy(static branch => branch.Target)
            .ToArray();
        var emitted = LoopCopyCost.EmittedBefore(instructions);
        var candidates = new List<Candidate>();
        for (var back = 2; back < instructions.Length; back++)
        {
            if (instructions[back] is not { Operand: CilOperand.BranchTarget { Offset: var headOffset } } ||
                indices[headOffset] is not (> 0 and var head) || head >= back ||
                instructions[head - 1] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var conditionOffset } } ||
                !indices.TryGetValue(conditionOffset, out var condition) || condition <= head || condition >= back ||
                emitted[back + 1] - emitted[head] > ArrayLoopVersioner.LoopInstructionBudget ||
                Entries(branches, head, condition, back) is not var (entries, nested) ||
                _conditions.Read(new ByRefLoop(body, head, condition, back, targets)) is not { Counter: var counter } loopCondition ||
                body.Locals[counter] is not (CliValueKind.I4 or CliValueKind.NativeInt) ||
                addressed.Contains((false, counter)))
            {
                continue;
            }
            var written = Enumerable.Range(head, back - head)
                .Where(index => instructions[index].Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
                .Select(index => (Argument: instructions[index].Operation == CilOperation.StoreArgument,
                    Index: ((CilOperand.Index)instructions[index].Operand).Value))
                .ToList();
            // The update the reader found is the counter's only store in the loop.
            if (written.Count(store => store == (false, counter)) != 1 || !Invariant(loopCondition.Bound, written.ToHashSet(), addressed))
            {
                continue;
            }
            var reads = Reads(body, loopCondition, written, addressed, targets, branches);
            List<Inner> inners = [];
            if (nested.Count != 0)
            {
                if (Inners(instructions, candidates, head, back, loopCondition, nested, written.ToHashSet(), targets) is not { } held ||
                    _fallback.Fallback(body, head - 1, entries).IsEmpty)
                {
                    continue;
                }
                inners = held.SelectMany(static inner => inner.Inners).ToList();
                foreach (var (candidate, _) in held) candidates.Remove(candidate);
            }
            if (reads.Count != 0 || inners.Count != 0) candidates.Add(new(head, condition, back, loopCondition, entries, reads, inners));
        }
        if (candidates.Count == 0) return body;

        // A copy counts with a counter of its own, which it hands back to the loop's on the way to an exit that reads it.
        var liveness = CilSlotLiveness.Compute(instructions, indices, candidates.Select(static candidate => (false, candidate.Counter.Counter)));
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        foreach (var candidate in candidates)
        {
            var copyCounter = locals.Count;
            locals.Add(body.Locals[candidate.Counter.Counter]);
            localTypes.Add(body.LocalSignatureTypes[candidate.Counter.Counter]);
            var live = Exits(instructions, indices, candidate.Head, candidate.Back)
                .Where(exit => liveness.IsLive((false, candidate.Counter.Counter), exit))
                .ToHashSet();
            replacements[candidate.Head - 1] = Versioned(body, candidate, copyCounter, live, indices, targets);
            // Other ways into the condition reach the tests too, where the jump before the head did.
            var entry = new CilOperand.BranchTarget(instructions[candidate.Head - 1].Offset);
            foreach (var source in candidate.Entries) replacements[source] = [instructions[source] with { Operand = entry }];
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            // A fallback to the twin pushes every argument.
            MaxStack = Math.Max(body.MaxStack + TestStack, body.Method.WasmParameterTypes.Length),
            Locals = locals.ToImmutable(),
            LocalSignatureTypes = localTypes.ToImmutable(),
        };
    }

    // In place of the jump into the loop: the tests, the copy's counter set to the loop's, a jump to the copy's
    // condition, the copy, a jump past the loop, the copy's ways out to exits that read the counter, and the original
    // jump, where a failed test lands. The copy counts with a counter of its own, so each loop keeps one initialization
    // and one update of its counter, as the array passes after this one require of a counted loop, and hands it back to
    // the loop's counter on its way to an exit in live, where the counter is read before it is written; a counter the
    // loop initializes to a constant just before its jump, when nothing else enters the loop, starts the copy's at that
    // constant too.
    private List<CilInstruction> Versioned(
        CilMethodBody body, Candidate candidate, int copyCounter, HashSet<int> live, Dictionary<int, int> indices,
        HashSet<int> targets)
    {
        var (head, condition, back, loopCondition, entries, reads, inners) = candidate;
        var counter = loopCondition.Counter;
        var instructions = body.Instructions;
        var list = new List<CilInstruction>();
        var failure = new CilOperand.BranchTarget(int.MinValue);
        void Add(CilOperation operation, CilOperand? operand) => list.Add(Instruction(operation, operand ?? new CilOperand.None()));

        // The loop's own reads, then each inner loop's, whose counter starts at its constant.
        var firstTest = true;
        if (reads.Count != 0) Test(loopCondition, reads, null);
        foreach (var inner in inners) Test(inner.Counter, inner.Reads, inner.Initial);

        // The tests of reads whose counter range proves: where the proof does not hold on entry, and each run of reads.
        void Test(ByRefLoopCondition range, List<Read> tested, int? initial)
        {
            var native = body.Locals[range.Counter] == CliValueKind.NativeInt;
            void Constant(int value)
            {
                Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));
                if (native) Add(CilOperation.ConvertNativeInt, null);
            }
            // What the range pushes, the counter's value on entry being the constant it starts at, where it has one.
            void Pushed(ImmutableArray<CilInstruction> pushed)
            {
                foreach (var instruction in pushed)
                {
                    if (initial is { } start && Key(instruction) is (false, var local) && local == range.Counter) Constant(start);
                    else list.Add(Copy(instruction));
                }
            }
            void LowestBase() => Pushed(range.LowestBase);
            // The least counter value a read sees, plus k: the first read's index for k = kmin.
            void Lowest(int k)
            {
                LowestBase();
                if (range.LowestOffset + k == 0) return;
                Constant(range.LowestOffset + k);
                Add(CilOperation.Add, null);
            }

            // Where the condition's own proof does not hold on entry.
            if (!range.Failure.IsEmpty)
            {
                Pushed(range.Failure);
                if (!firstTest) Add(CilOperation.BitwiseOr, null);
                firstTest = false;
            }
            foreach (var group in tested.Where(static read => !read.Constant).GroupBy(read => (
                Key(instructions[read.Base]),
                Method(instructions[read.Add]).MethodArguments[0].CanonicalName,
                read.Conversion is { } conversion ? instructions[conversion].Operation : CilOperation.Nop,
                Method(instructions[read.Add]).Signature.ParameterTypes[1])))
            {
                var first = group.First();
                var add = instructions[first.Add];
                var element = Method(add).MethodArguments[0];
                var low = group.Min(static read => read.Offset);
                var high = group.Max(static read => read.Offset);
                // lowest + kmin < 0 fails: below it the reads would not be a run from the reference.
                Lowest(low);
                Constant(0);
                Add(CilOperation.CompareLessThanSigned, null);
                if (!firstTest) Add(CilOperation.BitwiseOr, null);
                firstTest = false;
                // An int index the read sign-extends must stay within int: highest + kmax > int.MaxValue fails, which the
                // highest value always passes while its offset plus kmax is at most 0.
                var zeroExtends = first.Conversion is { } widening && instructions[widening].Operation == CilOperation.ConvertNativeUInt;
                if (!native && range.HighestOffset + high > 0 && !zeroExtends)
                {
                    Pushed(range.HighestBase);
                    Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(int.MaxValue - high - range.HighestOffset));
                    Add(CilOperation.CompareGreaterThanSigned, null);
                    Add(CilOperation.BitwiseOr, null);
                }
                NonZeroAddressRange.PushMayHoldZero(
                    Add,
                    () =>
                    {
                        list.Add(Copy(instructions[first.Base]));
                        Lowest(low);
                        if (first.Conversion is { } conversion) list.Add(Copy(instructions[conversion]));
                        list.Add(Copy(add));
                    },
                    () =>
                    {
                        // (highest + kmax) - (lowest + kmin), which an int computes exactly modulo 2^32.
                        Pushed(range.HighestBase);
                        LowestBase();
                        Add(CilOperation.Subtract, null);
                        Constant(range.HighestOffset + high - range.LowestOffset - low);
                        Add(CilOperation.Add, null);
                    },
                    element);
                Add(CilOperation.BitwiseOr, null);
            }
            // A constant read's element is one address wherever the counter is: the copy reads it unchecked where it is
            // not 0 (nor in the element's last bytes below the top of the address space, which a run of one element
            // tests).
            foreach (var group in tested.Where(static read => read.Constant).GroupBy(read => (
                Key(instructions[read.Base]),
                Method(instructions[read.Add]).MethodArguments[0].CanonicalName,
                read.Conversion is { } conversion ? instructions[conversion].Operation : CilOperation.Nop,
                read.Offset)))
            {
                var first = group.First();
                NonZeroAddressRange.PushMayHoldZero(
                    Add,
                    () =>
                    {
                        list.Add(Copy(instructions[first.Base]));
                        Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(first.Offset));
                        if (first.Conversion is { } conversion) list.Add(Copy(instructions[conversion]));
                        list.Add(Copy(instructions[first.Add]));
                    },
                    () => Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                    Method(instructions[first.Add]).MethodArguments[0]);
                Add(CilOperation.BitwiseOr, null);
            }
        }
        // Every test's failure taken together, so the tests branch once.
        Add(CilOperation.BranchIfTrue, failure);

        if (entries.Count == 0 && Initial(instructions, head - 1, counter, targets) is { } initial)
        {
            Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(initial));
        }
        else
        {
            Add(CilOperation.LoadLocal, new CilOperand.Index(counter));
        }
        Add(CilOperation.StoreLocal, new CilOperand.Index(copyCounter));

        // The copy, each read marked; branches within the loop go to the copy, others where they went, through a way out
        // that hands the counter back where the exit reads it.
        var marked = reads.Concat(inners.SelectMany(static inner => inner.Reads)).Select(static read => read.Add).ToHashSet();
        var positions = new Dictionary<int, int>();
        var copyStart = list.Count + 1;
        var position = copyStart;
        for (var index = head; index <= back; index++)
        {
            positions[index] = position;
            position += marked.Contains(index) ? 2 : 1;
        }
        var past = back + 1;
        position += live.Contains(past) ? 3 : 1;
        var ways = new Dictionary<int, int>();
        for (var index = head; index <= back; index++)
        {
            if (instructions[index].Operand is CilOperand.BranchTarget { Offset: var target } &&
                indices[target] is var exit && (exit < head || exit > back) && live.Contains(exit) && ways.TryAdd(exit, position))
            {
                position += 3;
            }
        }
        void HandBack()
        {
            Add(CilOperation.LoadLocal, new CilOperand.Index(copyCounter));
            Add(CilOperation.StoreLocal, new CilOperand.Index(counter));
        }
        Add(CilOperation.Branch, RenumberedInstructions.Local(positions[condition]));
        for (var index = head; index <= back; index++)
        {
            var instruction = instructions[index];
            var operand = instruction.Operand switch
            {
                CilOperand.BranchTarget { Offset: var target } when indices[target] is var destination && destination >= head && destination <= back =>
                    RenumberedInstructions.Local(positions[destination]),
                CilOperand.BranchTarget { Offset: var target } when ways.TryGetValue(indices[target], out var way) =>
                    RenumberedInstructions.Local(way),
                CilOperand.Index { Value: var local } when local == counter &&
                    instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal => new CilOperand.Index(copyCounter),
                var unchanged => unchanged,
            };
            // Each copied instruction reports its own line, where the copy, spliced in for the loop's entry branch, would
            // report the branch's: a frame in the copy (a call that throws) reads as O0's.
            list.Add(new CilInstruction(0, 1, instruction.Operation, operand)
            {
                SequencePointOffset = instruction.LineOffset,
                CallSite = instruction.CallSite,
                InlinedFrom = instruction.InlinedFrom,
                Suspends = instruction.Suspends,
            });
            if (marked.Contains(index))
            {
                var element = Method(instruction).MethodArguments[0];
                Add(CilOperation.Call, new CilOperand.MethodInstance(_methods.Resolve(VectorLoopMethod.NonZeroAddress, element)));
            }
        }
        if (live.Contains(past)) HandBack();
        Add(CilOperation.Branch, new CilOperand.BranchTarget(instructions[back].NextOffset));
        foreach (var (exit, _) in ways.OrderBy(static way => way.Value))
        {
            HandBack();
            Add(CilOperation.Branch, new CilOperand.BranchTarget(instructions[exit].Offset));
        }
        // A failed test runs the original loop, or what the fallback runs in its place (the method's twin).
        var original = list.Count;
        var fallback = _fallback.Fallback(body, head - 1, entries);
        if (fallback.IsEmpty) list.Add(instructions[head - 1]);
        else list.AddRange(fallback);
        for (var index = 0; index < copyStart; index++)
        {
            if (list[index].Operand == failure) list[index] = list[index] with { Operand = RenumberedInstructions.Local(original) };
        }
        return list;
    }

    // The constant the counter holds at the jump into the loop: `ldc.i4 C; stloc i` before it, with C not negative and
    // nothing between them that branches or that a branch reaches; null otherwise.
    private static int? Initial(ImmutableArray<CilInstruction> instructions, int jump, int counter, HashSet<int> targets)
    {
        for (var index = jump - 1; index > 0; index--)
        {
            var instruction = instructions[index];
            if (targets.Contains(instructions[index + 1].Offset) || instruction.Operand is CilOperand.BranchTarget ||
                instruction.Operation is CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow)
            {
                return null;
            }
            if (instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } && local == counter)
            {
                // A store a branch reaches stores what that branch's path pushed, as `i = flag ? 0 : 2` joins there.
                return !targets.Contains(instruction.Offset) &&
                    instructions[index - 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= 0 and var value } }
                        ? value
                        : null;
            }
        }
        return null;
    }

    // Where control goes on leaving the loop: past its back edge, and the targets of its branches out.
    private static List<int> Exits(ImmutableArray<CilInstruction> instructions, Dictionary<int, int> indices, int head, int back)
    {
        var exits = new List<int> { back + 1 };
        for (var index = head; index <= back; index++)
        {
            if (instructions[index].Operand is CilOperand.BranchTarget { Offset: var target } &&
                indices[target] is var destination && (destination < head || destination > back))
            {
                exits.Add(destination);
            }
        }
        return exits;
    }

    // The branches from outside [head, back] into it, other than the jump before its head, when each reaches the
    // condition, so the loop is entered only at its condition (specialization can leave two jumps there: upstream's
    // `if (default(T) != null || ...)` before its search loops), and the back edges of loops it holds, every branch inside
    // back short of the head but its own back edge; null otherwise. Only the branches into the range are looked at, found
    // by their target.
    private static (List<int> Entries, List<(int Target, int Source)> Nested)? Entries(
        (int Target, int Source)[] branches, int head, int condition, int back)
    {
        int low = 0, high = branches.Length;
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            if (branches[middle].Target < head) low = middle + 1;
            else high = middle;
        }
        var entries = new List<int>();
        var nested = new List<(int Target, int Source)>();
        for (var index = low; index < branches.Length && branches[index].Target <= back; index++)
        {
            var (target, source) = branches[index];
            if (source >= head && source <= back)
            {
                if (target < source && source != back) nested.Add((target, source));
            }
            else if (source != head - 1)
            {
                if (target != condition) return null;
                entries.Add(source);
            }
        }
        return (entries, nested);
    }

    // The candidates a loop holds, each with what rides along with the loop's own test (its own reads and those of the
    // loops it holds in turn), when every loop it holds lies wholly where its reads see its counter's range (between
    // ReadsFrom and ReadsTo, which its counter's update and its condition are not), and every candidate among them is
    // entered only by the jump before its head, with its counter set to a constant just before that jump (Initial), and
    // reads no variable the outer loop writes, but for that counter, in its range or its reads' references; null
    // otherwise. A candidate the outer loop's test cannot carry would lose its own test in the outer loop's copy.
    private static List<(Candidate Candidate, List<Inner> Inners)>? Inners(
        ImmutableArray<CilInstruction> instructions,
        List<Candidate> candidates,
        int head,
        int back,
        ByRefLoopCondition range,
        List<(int Target, int Source)> nested,
        HashSet<(bool Argument, int Index)> written,
        HashSet<int> targets)
    {
        if (nested.Any(edge => edge.Target < range.ReadsFrom || edge.Source >= range.ReadsTo)) return null;
        var held = new List<(Candidate, List<Inner>)>();
        foreach (var candidate in candidates.Where(candidate => candidate.Head > head && candidate.Back < back))
        {
            if (candidate.Entries.Count != 0 || Initial(instructions, candidate.Head - 1, candidate.Counter.Counter, targets) is not { } initial)
            {
                return null;
            }
            List<Inner> carried = [new(candidate.Counter, candidate.Reads, initial), .. candidate.Inners];
            if (carried.Any(inner => inner.Counter.LowestBase.Concat(inner.Counter.HighestBase).Concat(inner.Counter.Failure)
                    .Concat(inner.Reads.Select(read => instructions[read.Base]))
                    .Any(instruction => Key(instruction) is { } variable && variable != (false, inner.Counter.Counter) && written.Contains(variable))))
            {
                return null;
            }
            held.Add((candidate, carried));
        }
        return held;
    }

    // Constants, and locals and arguments the loop does not write and nothing takes the address of (a write through a
    // reference to one would move the bound past what the test covered), combined by add, subtract and conversions.
    private static bool Invariant(
        ImmutableArray<CilInstruction> bound, HashSet<(bool Argument, int Index)> written, HashSet<(bool Argument, int Index)> addressed)
    {
        var depth = 0;
        foreach (var instruction in bound)
        {
            switch (instruction.Operation)
            {
                case CilOperation.Nop:
                    break;
                case CilOperation.LoadInt32:
                    depth++;
                    break;
                case CilOperation.LoadLocal or CilOperation.LoadArgument:
                    var variable = Key(instruction)!.Value;
                    if (written.Contains(variable) || addressed.Contains(variable)) return false;
                    depth++;
                    break;
                case CilOperation.Add or CilOperation.Subtract:
                    if (--depth < 1) return false;
                    break;
                case CilOperation.ConvertInt32 or CilOperation.ConvertNativeInt:
                    if (depth < 1) return false;
                    break;
                default:
                    return false;
            }
        }
        return depth == 1;
    }

    // Unsafe.Add of the counter plus a constant to a reference the loop does not write, in the region where the reads see
    // the range the condition proves (before a rising counter's update, after a falling one's), which no branch enters
    // part way through or between the call and what reads its result. The index may also be a copy of the counter plus a
    // constant, as an inlined indexer keeps `values[i + 1]`'s index in its parameter's local: one the loop stores once,
    // in that region, before the read on every path to it.
    private List<Read> Reads(
        CilMethodBody body,
        ByRefLoopCondition range,
        List<(bool Argument, int Index)> stores,
        HashSet<(bool Argument, int Index)> addressed,
        HashSet<int> targets,
        (int Target, int Source)[] branches)
    {
        var instructions = body.Instructions;
        var (counter, head, update) = (range.Counter, range.ReadsFrom, range.ReadsTo);
        var written = stores.ToHashSet();
        var kind = body.Locals[counter];
        // Locals stored once in the loop, in the reads' region, as the counter plus a constant: where and what offset.
        var copies = new Dictionary<int, (int Store, int Offset)>();
        // Locals stored once in the loop, in the reads' region, from an int32 constant: where and what constant.
        var constants = new Dictionary<int, (int Store, int Value)>();
        foreach (var group in stores.Where(static store => !store.Argument).GroupBy(static store => store.Index))
        {
            if (group.Count() != 1 || group.Key == counter || addressed.Contains((false, group.Key)) || body.Locals[group.Key] != kind) continue;
            for (var store = head; store < update; store++)
            {
                if (instructions[store] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } ||
                    local != group.Key)
                {
                    continue;
                }
                var value = Previous(instructions, store, head);
                if (body.Locals[local] == CliValueKind.I4 && value >= head && !targets.Contains(instructions[store].Offset) &&
                    instructions[value] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var fixedValue } })
                {
                    constants[local] = (store, fixedValue);
                }
                if (Index(instructions, Previous(instructions, store, head), head, counter, kind) is var (start, copied) &&
                    !Enumerable.Range(start + 1, store - start).Any(next => targets.Contains(instructions[next].Offset)))
                {
                    copies[local] = (store, copied);
                }
                break;
            }
        }
        var reads = new List<Read>();
        for (var add = head + 2; add < update; add++)
        {
            if (Intrinsic(instructions[add]) != RuntimeIntrinsic.UnsafeAdd)
            {
                continue;
            }
            // Unsafe.Add<T>(source, elementOffset): every overload's offset is an int or a native int, and the pointer
            // overload's source is no reference.
            var parameters = Method(instructions[add]).Signature.ParameterTypes;
            var offset = parameters[1];
            if (parameters[0] != CliValueKind.ManagedAddress || targets.Contains(instructions[add + 1].Offset))
            {
                continue;
            }
            int? conversion = Previous(instructions, add, head) is var before && before >= head &&
                instructions[before].Operation is CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt
                ? before
                : null;
            var end = Previous(instructions, conversion ?? add, head);
            var parsed = Index(instructions, end, head, counter, kind);
            if (parsed is null && end >= head &&
                instructions[end] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var copy } } &&
                copies.TryGetValue(copy, out var source) && source.Store < end && !Bypassed(branches, source.Store, end))
            {
                parsed = (end, source.Offset);
            }
            // An index that is an int32 constant reads one element wherever the counter is.
            var constant = parsed is not null || end < head ? null : instructions[end] switch
            {
                { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var k } } => k,
                { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
                    when constants.TryGetValue(local, out var stored) && stored.Store < end && !Bypassed(branches, stored.Store, end) =>
                    stored.Value,
                _ => (int?)null,
            };
            if (constant is { } fixedIndex) parsed = (end, fixedIndex);
            if (parsed is not var (index, step) ||
                (constant is null ? kind : CliValueKind.I4, conversion is null, offset) is not ((CliValueKind.I4, true, CliValueKind.I4) or
                    (CliValueKind.I4, false, CliValueKind.NativeInt) or (CliValueKind.NativeInt, true, CliValueKind.NativeInt)))
            {
                continue;
            }
            // The reference pushed before the index; one before the loop's start is the jump into it, no variable.
            var reference = Previous(instructions, index, head);
            if (Key(instructions[reference]) is not { } variable ||
                written.Contains(variable) || addressed.Contains(variable) ||
                !IsReference(body, variable) ||
                Enumerable.Range(reference + 1, add - reference).Any(next => targets.Contains(instructions[next].Offset)))
            {
                continue;
            }
            reads.Add(new(reference, add, conversion, step, constant is not null));
        }
        // Constant reads ride along with the counter's: a loop that reads only fixed elements keeps its checks.
        return reads.Any(static read => !read.Constant) ? reads : [];
    }

    // Whether a branch from before a copy's store, or the store itself, reaches the code after it up to a read, so the read
    // could see the copy without the store having run in this iteration. A branch from later in the loop goes back only to
    // the head of a loop the loop holds; where that head lies after the store, the jump into that loop either comes from
    // before the store, and this finds it, or follows the store.
    private static bool Bypassed((int Target, int Source)[] branches, int store, int read)
    {
        int low = 0, high = branches.Length;
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            if (branches[middle].Target <= store) low = middle + 1;
            else high = middle;
        }
        for (var index = low; index < branches.Length && branches[index].Target <= read; index++)
        {
            if (branches[index].Source <= store) return true;
        }
        return false;
    }

    // The counter, or the counter plus or minus a constant k (as the native int k for a native counter), ending at end:
    // its first instruction and the offset; null otherwise.
    private static (int Start, int Offset)? Index(
        ImmutableArray<CilInstruction> instructions, int end, int head, int counter, CliValueKind kind)
    {
        // An end before head is head - 1, the jump into the loop, which neither form matches.
        if (instructions[end] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } })
        {
            return local == counter ? (end, 0) : null;
        }
        if (instructions[end].Operation is not (CilOperation.Add or CilOperation.Subtract)) return null;
        var constant = Previous(instructions, end, head);
        if (kind == CliValueKind.NativeInt && constant >= head && instructions[constant].Operation == CilOperation.ConvertNativeInt)
        {
            constant = Previous(instructions, constant, head);
        }
        var load = Previous(instructions, constant, head);
        return load >= head &&
            instructions[constant] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > int.MinValue and var k } } &&
            instructions[load] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } && read == counter
            ? (load, instructions[end].Operation == CilOperation.Add ? k : -k)
            : null;
    }

    // The instruction before index, past any nops, or one before first when there is none.
    private static int Previous(ImmutableArray<CilInstruction> instructions, int index, int first)
    {
        do index--;
        while (index >= first && instructions[index].Operation == CilOperation.Nop);
        return index;
    }

    private static (bool Argument, int Index)? Key(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => (false, local),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => (true, argument),
        _ => null,
    };

    private static bool IsReference(CilMethodBody body, (bool Argument, int Index) variable)
    {
        if (!variable.Argument) return body.Locals[variable.Index] == CliValueKind.ManagedAddress;
        var parameter = body.Method.IsStatic ? variable.Index : variable.Index - 1;
        return parameter >= 0 && body.Method.Signature.ParameterTypes[parameter] == CliValueKind.ManagedAddress;
    }

    private RuntimeIntrinsic? Intrinsic(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance } &&
        _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic)
            ? intrinsic
            : null;

    private static MethodInstanceModel Method(CilInstruction call) => ((CilOperand.MethodInstance)call.Operand).Value;

    private static CilInstruction Copy(CilInstruction instruction) => Instruction(instruction.Operation, instruction.Operand);

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
