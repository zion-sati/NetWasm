// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// An enumerator's inlined MoveNext advances its index after testing the next value (`int index = _index + 1; if (index
// < _length) { _index = index; return true; }`), so a foreach over it ends in `next = i + c; if (next >= bound) leave;
// i = next;` and a branch back to the head, entered at that test by a branch just before the head. The loop passes read
// a counted loop, `i = i + c; if (i < bound) goto head`, entered at the test with the counter already stepped, so this
// becomes one. The store may also come first thing in the loop, where an inlined iterator's blocks leave it. The entry
// steps the counter before its jump (a constant stored just before it is stepped in place), and the test reads the
// stepped counter. Both compute the same values modulo 2^32 and test them alike, so the loop runs the same iterations
// with the same counter; only its way out past the test leaves the counter one step further, which a step back on that
// edge undoes where the counter is read outside the loop (and the loop is not inside a protected block, whose handler
// could read it after the bound throws). The next value must be read only by the test and the store, or by the loop past
// the store where nothing else stores the counter; the counter's address never taken, and the bound a short computation
// that neither reads the counter nor branches. Nothing else may enter the test, so the work is linear in the body.
//
// An array's enumerator tests without a sign, `(uint)index < (uint)length`, and the test keeps reading its values so here. With a
// sign it says the same only where neither is negative: a length never is, nor is a counter that starts at 0 and only rises while
// it is below one. That has to be proven of each loop before its test may change.
internal sealed class NextIndexLoopNormalizer(
    INonFallthroughEntryFinder entries, IBranchLandingReader landings, IRangeEntryChecker ranges) : IMethodRewriteRule
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IBranchLandingReader _landings = landings ?? throw new ArgumentNullException(nameof(landings));
    private readonly IRangeEntryChecker _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    // A test longer than this is not an enumerator's, which bounds the work per loop.
    private const int MaximumTestLength = 32;

    // How far back from the entry's jump the counter's constant initialization is looked for.
    private const int MaximumInitializationDistance = 16;

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        var uses = LocalUses.Of(body);
        var landings = _landings.Read(instructions, indices);
        // Where a branch lands or a protected region starts or ends: no rewrite may move one.
        var targets = _entries.Find(body);

        // Each rewrite touches its entry's jump, its start's constant and its test, which no other loop's touches: an
        // entry's jump branches forward, a test's only unconditional jump branches back, and the start's search stops at
        // any branch.
        List<CilInstruction>[]? replacements = null;
        // The next values a loop reads for its counter, each with that counter.
        var copies = new Dictionary<int, CilOperand>();
        for (var back = 0; back < instructions.Length; back++)
        {
            if (Match(body, indices, uses, landings, targets, back) is not { } match) continue;
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            Rewrite(instructions, replacements, match);
            copies.Add(match.Copy, new CilOperand.Index(match.Counter));
        }
        for (var index = 0; copies.Count > 0 && index < instructions.Length; index++)
        {
            // The test's load reads the counter by now, and the store's is gone.
            if (replacements![index] is [{ Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } load] &&
                copies.TryGetValue(local, out var counter))
            {
                replacements[index] = [load with { Operand = counter }];
            }
        }
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with { MaxStack = Math.Max(2, body.MaxStack) };
    }

    private sealed record Loop(
        int Entry, int Head, int Next, int Tested, int Exit, int Reload, int Store, int Back,
        int Counter, int Copy, int Step, bool Native, int? Folded, bool StepBack);

    // The loop whose branch back is at back, when it has the shape above.
    private Loop? Match(
        CilMethodBody body, Dictionary<int, int> indices, LocalUses uses, BranchLandings landings,
        IReadOnlySet<int> targets, int back)
    {
        var instructions = body.Instructions;
        var sequence = new InstructionSequence(instructions);
        if (instructions[back] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var headOffset } } ||
            headOffset >= instructions[back].Offset ||
            !indices.TryGetValue(headOffset, out var head) || head == 0 ||
            instructions[head - 1] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var testOffset } } ||
            !indices.TryGetValue(testOffset, out var test) || test <= head || test >= back || back - test > MaximumTestLength)
        {
            return null;
        }
        // `ldloc i; ldc.i4 c [conv.i]; add; stloc next; ldloc next; <bound>; bge exit; ldloc next; stloc i; br head`.
        var load = sequence.Next(test - 1, back);
        if (instructions[load] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var counter } } ||
            (uint)counter >= (uint)body.Locals.Length ||
            body.Locals[counter] is not (CliValueKind.I4 or CliValueKind.NativeInt) ||
            uses.Addressed[counter])
        {
            return null;
        }
        var kind = body.Locals[counter];
        var native = kind == CliValueKind.NativeInt;
        var constant = sequence.Next(load, back);
        var add = sequence.Next(constant, back);
        if (native)
        {
            if (instructions[add].Operation != CilOperation.ConvertNativeInt) return null;
            add = sequence.Next(add, back);
        }
        var stored = sequence.Next(add, back);
        var tested = sequence.Next(stored, back);
        if (instructions[constant] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > 0 and var step } } ||
            instructions[add].Operation != CilOperation.Add ||
            instructions[stored] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var next } } ||
            next == counter || (uint)next >= (uint)body.Locals.Length || body.Locals[next] != kind ||
            !Loads(instructions[tested], next) ||
            uses.Addressed[next] || uses.Stores[next] != 1)
        {
            return null;
        }
        var exit = Bound(instructions, tested + 1, back, counter, next);
        if (exit < 0 ||
            instructions[exit] is not
            {
                Operation: CilOperation.BranchIfGreaterThanOrEqualSigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned,
                Operand: CilOperand.BranchTarget { Offset: var exitOffset },
            } ||
            exitOffset >= instructions[head].Offset && exitOffset <= instructions[back].Offset)
        {
            return null;
        }
        // The store comes on the way back or first thing in the loop, which then only the way back enters.
        var first = sequence.Next(exit, back) == back;
        var reload = first ? sequence.Next(head - 1, test) : sequence.Next(exit, back);
        var store = sequence.Next(reload, back);
        if (!Loads(instructions[reload], next) ||
            instructions[store] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var restored } } ||
            restored != counter ||
            (first ? landings.ByLanding[head].Length != 1 || targets.Contains(instructions[store].Offset) : sequence.Next(store, back) != back))
        {
            return null;
        }
        // The rest of the loop reads the same in the next value as in the counter: it comes after a test that set the first,
        // and the one other store of the counter is not in the loop.
        if (uses.Loads[next] > 2 && (uses.Stores[counter] != 2 || uses.FirstStore[counter] >= head && uses.LastStore[counter] <= back ||
            uses.FirstLoad[next] < head || uses.LastLoad[next] > back || _ranges.IsEnteredFromOutside(landings, head - 1, back + 1)))
        {
            return null;
        }
        // Nothing enters the test but its first instruction, and only from the loop or the entry's jump.
        for (var index = test + 1; index <= back; index++)
        {
            if (targets.Contains(instructions[index].Offset)) return null;
        }
        if (landings.ByLanding[test].Any(source => source < head - 1 || source > back)) return null;
        // The counter read outside the loop must see the value it had on the way out.
        var readOutside = uses.FirstLoad[counter] < head || uses.LastLoad[counter] > back;
        if (readOutside && Protected(body, instructions[test].Offset)) return null;
        var entry = head - 1;
        var folded = native ? null : Initialization(instructions, targets, entry, counter, step);
        return new(entry, head, stored, tested, exit, reload, store, back, counter, next, step, native, folded, readOutside);
    }

    // The `ldc.i4 k` of `ldc.i4 k; stloc i` that a short straight run with no other access to the counter leads from to
    // the entry's jump, so the constant can be stepped in place; null when there is none or k + step leaves int.
    private static int? Initialization(
        ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> targets, int entry, int counter, int step)
    {
        for (var index = entry; index >= 1 && entry - index < MaximumInitializationDistance; index--)
        {
            var instruction = instructions[index];
            if (index != entry && (instruction.Operand is CilOperand.BranchTarget || targets.Contains(instructions[index + 1].Offset)))
            {
                return null;
            }
            if (instruction.Operand is not CilOperand.Index { Value: var local } || local != counter ||
                instruction.Operation is not (CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress))
            {
                continue;
            }
            return instruction.Operation == CilOperation.StoreLocal && !targets.Contains(instruction.Offset) &&
                instructions[index - 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var initial } } &&
                (long)initial + step <= int.MaxValue
                    ? index - 1
                    : null;
        }
        return null;
    }

    // The branch that ends the bound pushed from start on: the bound reads neither the counter nor the next value,
    // branches nowhere and pushes one value; -1 when it is not such.
    private static int Bound(ImmutableArray<CilInstruction> instructions, int start, int back, int counter, int next)
    {
        var depth = 0;
        for (var index = start; index < back; index++)
        {
            var instruction = instructions[index];
            if (instruction.Operand is CilOperand.BranchTarget) return depth == 1 && index > start ? index : -1;
            var reads = instruction.Operand is CilOperand.Index { Value: var local } &&
                instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadLocalAddress &&
                (local == counter || local == next);
            switch (instruction.Operation)
            {
                case CilOperation.Nop:
                    break;
                case CilOperation.LoadLocal or CilOperation.LoadLocalAddress or CilOperation.LoadArgument or
                    CilOperation.LoadArgumentAddress or CilOperation.LoadInt32 when !reads:
                    depth++;
                    break;
                case CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.LoadArrayLength or
                    CilOperation.ConvertInt32 or CilOperation.ConvertNativeInt when depth >= 1:
                    break;
                default:
                    return -1;
            }
        }
        return -1;
    }

    // Whether the offset lies in a protected block.
    private static bool Protected(CilMethodBody body, int offset)
    {
        foreach (var region in body.ExceptionRegions)
        {
            if (offset >= region.TryOffset && offset < region.TryOffset + region.TryLength) return true;
        }
        return false;
    }

    private static void Rewrite(ImmutableArray<CilInstruction> instructions, List<CilInstruction>[] replacements, Loop loop)
    {
        var counter = new CilOperand.Index(loop.Counter);
        var testTarget = new CilOperand.BranchTarget(instructions[loop.Tested].Offset);
        List<CilInstruction> Step(CilOperation operation) => loop.Native
            ?
            [
                Instruction(CilOperation.LoadLocal, counter), Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(loop.Step)),
                Instruction(CilOperation.ConvertNativeInt, new CilOperand.None()), Instruction(operation, new CilOperand.None()),
                Instruction(CilOperation.StoreLocal, counter),
            ]
            :
            [
                Instruction(CilOperation.LoadLocal, counter), Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(loop.Step)),
                Instruction(operation, new CilOperand.None()), Instruction(CilOperation.StoreLocal, counter),
            ];

        if (loop.Folded is { } folded)
        {
            var initial = ((CilOperand.ConstantI4)instructions[folded].Operand).Value;
            replacements[folded] = [instructions[folded] with { Operand = new CilOperand.ConstantI4(initial + loop.Step) }];
            replacements[loop.Entry] = [instructions[loop.Entry] with { Operand = testTarget }];
        }
        else
        {
            replacements[loop.Entry] = [.. Step(CilOperation.Add), Instruction(CilOperation.Branch, testTarget)];
        }
        replacements[loop.Next] = [instructions[loop.Next] with { Operand = counter }];
        replacements[loop.Tested] = [instructions[loop.Tested] with { Operand = counter }];
        replacements[loop.Exit] =
        [
            instructions[loop.Exit] with
            {
                Operation = instructions[loop.Exit].Operation == CilOperation.BranchIfGreaterThanOrEqualSigned
                    ? CilOperation.BranchIfLessThanSigned
                    : CilOperation.BranchIfLessThanUnsigned,
                Operand = new CilOperand.BranchTarget(instructions[loop.Head].Offset),
            },
        ];
        replacements[loop.Reload] = [];
        replacements[loop.Store] = [];
        var exitOffset = ((CilOperand.BranchTarget)instructions[loop.Exit].Operand).Offset;
        replacements[loop.Back] = loop.StepBack ? Step(CilOperation.Subtract) : [];
        if (exitOffset != instructions[loop.Back].NextOffset)
        {
            replacements[loop.Back].Add(instructions[loop.Back] with { Operand = new CilOperand.BranchTarget(exitOffset) });
        }
    }

    // An ldloc always names its local by index.
    private static bool Loads(CilInstruction instruction, int local) =>
        instruction.Operation == CilOperation.LoadLocal && ((CilOperand.Index)instruction.Operand).Value == local;

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    // How often each local is loaded and stored, whether its address is taken, and where its first and last loads and stores
    // are, counted once over the body.
    private sealed record LocalUses(
        int[] Loads, int[] Stores, bool[] Addressed, int[] FirstLoad, int[] LastLoad, int[] FirstStore, int[] LastStore)
    {
        public static LocalUses Of(CilMethodBody body)
        {
            var count = body.Locals.Length;
            var uses = new LocalUses(new int[count], new int[count], new bool[count], new int[count], new int[count], new int[count], new int[count]);
            Array.Fill(uses.FirstLoad, int.MaxValue);
            Array.Fill(uses.LastLoad, -1);
            Array.Fill(uses.FirstStore, int.MaxValue);
            Array.Fill(uses.LastStore, -1);
            for (var index = 0; index < body.Instructions.Length; index++)
            {
                if (body.Instructions[index] is not { Operand: CilOperand.Index { Value: var local } } instruction ||
                    (uint)local >= (uint)count)
                {
                    continue;
                }
                switch (instruction.Operation)
                {
                    case CilOperation.LoadLocal:
                        uses.Loads[local]++;
                        uses.FirstLoad[local] = Math.Min(uses.FirstLoad[local], index);
                        uses.LastLoad[local] = index;
                        break;
                    case CilOperation.StoreLocal:
                        uses.Stores[local]++;
                        uses.FirstStore[local] = Math.Min(uses.FirstStore[local], index);
                        uses.LastStore[local] = index;
                        break;
                    case CilOperation.LoadLocalAddress:
                        uses.Addressed[local] = true;
                        break;
                }
            }
            return uses;
        }
    }
}
