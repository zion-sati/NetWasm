// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface INextIndexLoopNormalizer
{
    // The body with each loop that stores its counter's next value only after testing it counting as the loop passes
    // read a counted loop.
    CilMethodBody Rewrite(CilMethodBody body);
}

// An enumerator's inlined MoveNext advances its index after testing the next value (`int index = _index + 1; if (index
// < _length) { _index = index; return true; }`), so a foreach over it ends in `next = i + c; if (next >= bound) leave;
// i = next;` and a branch back to the head, entered at that test by a branch just before the head. The loop passes read
// a counted loop, `i = i + c; if (i < bound) goto head`, entered at the test with the counter already stepped, so this
// becomes one: the entry steps the counter before its jump (a constant stored just before it is stepped in place), and
// the test reads the stepped counter. Both compute the same values modulo 2^32 and test them alike, so the loop runs the
// same iterations with the same counter; only its way out past the test leaves the counter one step further, which a
// step back on that edge undoes where the counter is read outside the loop (and the loop is not inside a protected
// block, whose handler could read it after the bound throws). The next value must be read only by the test and the
// store, the counter's address never taken, and the bound a short computation that neither reads the counter nor
// branches. Nothing else may enter the test, so the work is linear in the body.
internal sealed class NextIndexLoopNormalizer(bool enabled) : INextIndexLoopNormalizer
{
    // A test longer than this is not an enumerator's, which bounds the work per loop.
    private const int MaximumTestLength = 32;

    // How far back from the entry's jump the counter's constant initialization is looked for.
    private const int MaximumInitializationDistance = 16;

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var instructions = body.Instructions;
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        var uses = LocalUses.Of(body);
        // Each branch target's branches, and where a branch lands or a protected region starts or ends: no rewrite may
        // move one.
        var branches = new Dictionary<int, List<int>>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operand is not CilOperand.BranchTarget { Offset: var target }) continue;
            if (!branches.TryGetValue(target, out var sources)) branches[target] = sources = [];
            sources.Add(index);
        }
        // Where a branch lands or a protected region starts or ends: no rewrite may move one.
        var targets = new HashSet<int>(branches.Keys);
        foreach (var region in body.ExceptionRegions)
        {
            targets.UnionWith([region.TryOffset, region.TryOffset + region.TryLength, region.HandlerOffset,
                region.HandlerOffset + region.HandlerLength]);
            if (region.FilterOffset is { } filter) targets.Add(filter);
        }

        // Each rewrite touches its entry's jump, its start's constant and its test, which no other loop's touches: an
        // entry's jump branches forward, a test's only unconditional jump branches back, and the start's search stops at
        // any branch.
        List<CilInstruction>[]? replacements = null;
        for (var back = 0; back < instructions.Length; back++)
        {
            if (Match(body, indices, uses, branches, targets, back) is not { } match) continue;
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            Rewrite(instructions, replacements, match);
        }
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with { MaxStack = Math.Max(2, body.MaxStack) };
    }

    private sealed record Loop(
        int Entry, int Head, int Next, int Tested, int Exit, int Reload, int Store, int Back,
        int Counter, int Step, bool Native, int? Folded, bool StepBack);

    // The loop whose branch back is at back, when it has the shape above.
    private static Loop? Match(
        CilMethodBody body, Dictionary<int, int> indices, LocalUses uses, Dictionary<int, List<int>> branches,
        HashSet<int> targets, int back)
    {
        var instructions = body.Instructions;
        if (instructions[back] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var headOffset } } ||
            headOffset >= instructions[back].Offset ||
            !indices.TryGetValue(headOffset, out var head) || head == 0 ||
            instructions[head - 1] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var testOffset } } ||
            !indices.TryGetValue(testOffset, out var test) || test <= head || test >= back || back - test > MaximumTestLength)
        {
            return null;
        }
        // `ldloc i; ldc.i4 c [conv.i]; add; stloc next; ldloc next; <bound>; bge exit; ldloc next; stloc i; br head`.
        var load = Next(instructions, test - 1, back);
        if (instructions[load] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var counter } } ||
            (uint)counter >= (uint)body.Locals.Length ||
            body.Locals[counter] is not (CliValueKind.I4 or CliValueKind.NativeInt) ||
            uses.Addressed[counter])
        {
            return null;
        }
        var kind = body.Locals[counter];
        var native = kind == CliValueKind.NativeInt;
        var constant = Next(instructions, load, back);
        var add = Next(instructions, constant, back);
        if (native)
        {
            if (instructions[add].Operation != CilOperation.ConvertNativeInt) return null;
            add = Next(instructions, add, back);
        }
        var stored = Next(instructions, add, back);
        var tested = Next(instructions, stored, back);
        if (instructions[constant] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > 0 and var step } } ||
            instructions[add].Operation != CilOperation.Add ||
            instructions[stored] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var next } } ||
            next == counter || (uint)next >= (uint)body.Locals.Length || body.Locals[next] != kind ||
            !Loads(instructions[tested], next) ||
            uses.Addressed[next] || uses.Stores[next] != 1 || uses.Loads[next] != 2)
        {
            return null;
        }
        var exit = Bound(instructions, tested + 1, back, counter, next);
        if (exit < 0 ||
            instructions[exit] is not { Operation: CilOperation.BranchIfGreaterThanOrEqualSigned, Operand: CilOperand.BranchTarget { Offset: var exitOffset } } ||
            exitOffset >= instructions[head].Offset && exitOffset <= instructions[back].Offset)
        {
            return null;
        }
        var reload = Next(instructions, exit, back);
        var store = Next(instructions, reload, back);
        if (!Loads(instructions[reload], next) ||
            instructions[store] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var restored } } ||
            restored != counter || Next(instructions, store, back) != back)
        {
            return null;
        }
        // Nothing enters the test but its first instruction, and only from the loop or the entry's jump.
        for (var index = test + 1; index <= back; index++)
        {
            if (targets.Contains(instructions[index].Offset)) return null;
        }
        if (branches[testOffset].Exists(source => source != head - 1 && (source < head || source > back))) return null;
        // The counter read outside the loop must see the value it had on the way out.
        var readOutside = uses.FirstLoad[counter] < head || uses.LastLoad[counter] > back;
        if (readOutside && Protected(body, instructions[test].Offset)) return null;
        var entry = head - 1;
        var folded = native ? null : Initialization(instructions, targets, entry, counter, step);
        return new(entry, head, stored, tested, exit, reload, store, back, counter, step, native, folded, readOutside);
    }

    // The `ldc.i4 k` of `ldc.i4 k; stloc i` that a short straight run with no other access to the counter leads from to
    // the entry's jump, so the constant can be stepped in place; null when there is none or k + step leaves int.
    private static int? Initialization(
        ImmutableArray<CilInstruction> instructions, HashSet<int> targets, int entry, int counter, int step)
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
                Operation = CilOperation.BranchIfLessThanSigned,
                Operand = new CilOperand.BranchTarget(instructions[loop.Head].Offset),
            },
        ];
        replacements[loop.Reload] = loop.StepBack ? Step(CilOperation.Subtract) : [];
        replacements[loop.Store] = [];
        var exitOffset = ((CilOperand.BranchTarget)instructions[loop.Exit].Operand).Offset;
        replacements[loop.Back] = exitOffset == instructions[loop.Back].NextOffset
            ? []
            : [instructions[loop.Back] with { Operand = new CilOperand.BranchTarget(exitOffset) }];
    }

    // An ldloc always names its local by index.
    private static bool Loads(CilInstruction instruction, int local) =>
        instruction.Operation == CilOperation.LoadLocal && ((CilOperand.Index)instruction.Operand).Value == local;

    // The instruction after index, past any nops, or last when there is none before it.
    private static int Next(ImmutableArray<CilInstruction> instructions, int index, int last)
    {
        do index++;
        while (index < last && instructions[index].Operation == CilOperation.Nop);
        return index;
    }

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    // How often each local is loaded and stored, whether its address is taken, and where its first and last loads are,
    // counted once over the body.
    private sealed record LocalUses(int[] Loads, int[] Stores, bool[] Addressed, int[] FirstLoad, int[] LastLoad)
    {
        public static LocalUses Of(CilMethodBody body)
        {
            var count = body.Locals.Length;
            var uses = new LocalUses(new int[count], new int[count], new bool[count], new int[count], new int[count]);
            Array.Fill(uses.FirstLoad, int.MaxValue);
            Array.Fill(uses.LastLoad, -1);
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
