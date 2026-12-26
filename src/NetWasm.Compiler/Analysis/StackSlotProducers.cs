// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Facts about one body: the instruction that pushed a value another
// instruction consumes, from the body's typed entry stacks, when it was pushed
// in the same block and no instruction between them reads or replaces that
// stack slot.
internal sealed record StackSlotProducers(
    CilMethodBody Body,
    IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> Stacks)
{
    private readonly IReadOnlySet<int> _entries = new NonFallthroughEntryFinder().Find(Body);
    private Dictionary<int, int>? _soleBranches;
    private Dictionary<int, int>? _indices;
    private int?[]? _tops;

    // Instructions that push nothing.
    private static readonly FrozenSet<CilOperation> PushNothing = new[]
    {
        CilOperation.Nop, CilOperation.StoreArgument, CilOperation.StoreLocal, CilOperation.Pop,
        CilOperation.StoreField, CilOperation.StoreStaticField, CilOperation.StoreObject, CilOperation.CopyObject,
        CilOperation.InitializeObject, CilOperation.CopyBlock, CilOperation.InitializeBlock, CilOperation.Branch,
        CilOperation.StoreArrayElement, CilOperation.StoreArrayElementReference, CilOperation.StoreRectangularArrayElement,
        CilOperation.BranchIfTrue, CilOperation.BranchIfFalse, CilOperation.BranchIfEqual, CilOperation.BranchIfNotEqual,
        CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanUnsigned,
        CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned,
        CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanUnsigned,
        CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualUnsigned,
    }.ToFrozenSet();

    // Instructions that push exactly one value, whatever they consume.
    private static readonly FrozenSet<CilOperation> PushOne = new[]
    {
        CilOperation.LoadArgument, CilOperation.LoadArgumentAddress, CilOperation.LoadLocal, CilOperation.LoadLocalAddress,
        CilOperation.LoadInt32, CilOperation.LoadInt64, CilOperation.LoadFloat32, CilOperation.LoadFloat64, CilOperation.LoadVector128,
        CilOperation.LoadNull, CilOperation.LoadString, CilOperation.LoadField, CilOperation.LoadFieldAddress,
        CilOperation.LoadStaticField, CilOperation.LoadStaticFieldAddress, CilOperation.LoadObject,
        CilOperation.LoadArrayLength, CilOperation.LoadArrayElement, CilOperation.LoadArrayElementAddress,
        CilOperation.LoadArrayElementReference, CilOperation.NewArray, CilOperation.Box, CilOperation.Unbox,
        CilOperation.UnboxAny, CilOperation.CastClass, CilOperation.IsInstance,
        CilOperation.ConvertNumeric, CilOperation.ConvertNativeInt, CilOperation.ConvertNativeUInt,
        CilOperation.Add, CilOperation.Subtract, CilOperation.Multiply, CilOperation.Divide, CilOperation.DivideUnsigned,
        CilOperation.Remainder, CilOperation.RemainderUnsigned, CilOperation.AddChecked, CilOperation.AddCheckedUnsigned,
        CilOperation.SubtractChecked, CilOperation.SubtractCheckedUnsigned, CilOperation.MultiplyChecked,
        CilOperation.MultiplyCheckedUnsigned, CilOperation.BitwiseAnd, CilOperation.BitwiseOr, CilOperation.BitwiseXor,
        CilOperation.ShiftLeft, CilOperation.ShiftRightSigned, CilOperation.ShiftRightUnsigned, CilOperation.Negate,
        CilOperation.OnesComplement, CilOperation.CompareEqual, CilOperation.CompareGreaterThanSigned,
        CilOperation.CompareGreaterThanUnsigned, CilOperation.CompareLessThanSigned, CilOperation.CompareLessThanUnsigned,
        CilOperation.Select, CilOperation.ShuffleConstant, CilOperation.ShufflePairConstant, CilOperation.ConvertInt32, CilOperation.ConvertInt32Unsigned,
        CilOperation.ConvertInt64, CilOperation.ConvertInt64Unsigned, CilOperation.ConvertFloat32, CilOperation.ConvertFloat64,
        CilOperation.ConvertFloatUnsigned, CilOperation.CheckFinite, CilOperation.SizeOf, CilOperation.LocalAllocate,
        CilOperation.DefaultValue, CilOperation.LoadTypeToken, CilOperation.LoadFieldToken, CilOperation.LoadMethodToken,
        CilOperation.LoadFunction, CilOperation.LoadVirtualFunction, CilOperation.CompareExchange,
        CilOperation.CreateReadOnlySpanFromRva, CilOperation.LoadStaticDataElement, CilOperation.MaterializeType,
        CilOperation.MaterializeMethod, CilOperation.MaterializeField, CilOperation.GetObjectType, CilOperation.GetTypeFacts,
        CilOperation.NewRectangularArray, CilOperation.NewBoundedRectangularArray, CilOperation.LoadRectangularArrayElement,
        CilOperation.LoadRectangularArrayElementAddress,
    }.ToFrozenSet();

    // Whether control can reach the instruction other than from the one before it.
    public bool Enters(int index) => _entries.Contains(Body.Instructions[index].Offset);

    // The producer of the value on top of the consumer's entry stack, as FindTop finds it, read from a table one walk
    // forward over the whole body fills the first time it is asked: constant work for each question, where FindTop
    // walks back from the consumer each time, for a caller asking of many consumers in one block.
    public int? Top(int consumer) => (_tops ??= Tops())[consumer];

    // The producer of the value on top of the consumer's entry stack.
    public int? FindTop(int consumer, bool acrossBranches = false, bool acrossThrowPaths = false) =>
        Stacks.TryGetValue(Body.Instructions[consumer].Offset, out var stack) && stack.Length > 0
            ? Find(consumer, stack.Length - 1, acrossBranches: acrossBranches, acrossThrowPaths: acrossThrowPaths)
            : null;

    // The producer of the value in `slot`, counted from the bottom of the
    // consumer's entry stack, which must be known. With `duplicates`, a dup
    // counts as the producer of the lower copy it leaves as well as the top one.
    // With `acrossBranches`, the walk continues from an instruction that only
    // one earlier branch reaches, with nothing falling into it, at that branch,
    // as past a bounds check's branch around its throw, and past a conditional
    // branch the consumer follows, whose targets see the value too. With
    // `acrossThrowPaths`, only where the branch's other path throws without
    // reading or replacing any value already on the stack, so the value the walk
    // finds has no other use. A conditional branch ends its block: a value under
    // its operands reaches its target as well as the instruction after it (the
    // XAML compiler's setters keep their receiver there across a type test).
    public int? Find(
        int consumer, int slot, bool duplicates = false, bool acrossBranches = false, bool acrossThrowPaths = false)
    {
        var after = Stacks[Body.Instructions[consumer].Offset].Length;
        for (var index = consumer - 1; index >= 0; index--)
        {
            // Another path could reach the consumer with a different value.
            if (_entries.Contains(Body.Instructions[index + 1].Offset))
            {
                if (!(acrossBranches || acrossThrowPaths) || !SoleBranches().TryGetValue(index + 1, out var branch) ||
                    !acrossBranches && !ThrowsAbove(branch, index + 1))
                {
                    return null;
                }
                index = branch;
            }
            else if (IsBranch(Body.Instructions[index]) &&
                !acrossBranches && !(acrossThrowPaths && TargetThrows(index)))
            {
                return null;
            }
            switch (Visit(index, ref after, slot, duplicates))
            {
                case Step.Pushed:
                    return index;
                case Step.Lost:
                    return null;
            }
        }
        return null;
    }

    // The producer of the value in `slot`, counted from the bottom, of the stack `after` deep that the instruction at
    // `last` leaves, looking back no further than `first`: the instructions from one to the other run one after another,
    // as a block's do. Entered where the value was on the stack when `first` began and none of them read or replaced it,
    // so it is the one every path into `first` brings; a `last` before `first` asks for `first`'s entry stack.
    public (int? Producer, bool Entered) FindInBlock(int first, int last, int after, int slot, bool duplicates = false)
    {
        for (var index = last; index >= first; index--)
        {
            switch (Visit(index, ref after, slot, duplicates))
            {
                case Step.Pushed:
                    return (index, false);
                case Step.Lost:
                    return (null, false);
            }
        }
        return (null, true);
    }

    // What one instruction of a walk back tells of the value in `slot`: the instruction at `index`, which leaves the stack
    // `after` deep, pushed it, read or replaced it, or passed it by, and `after` is then the depth it started at.
    private Step Visit(int index, ref int after, int slot, bool duplicates)
    {
        if (!Stacks.TryGetValue(Body.Instructions[index].Offset, out var stack))
        {
            return Step.Lost;
        }
        // Depth grows by one at most per instruction, so one that starts
        // at the slot's depth pushed it, as did one that is certain to
        // push a single value just below the depth after it.
        var pushed = Pushed(Body.Instructions[index]);
        if (stack.Length == slot || pushed == 1 && after - 1 == slot)
        {
            return Step.Pushed;
        }
        // An instruction's lowest stack slot is the depth after it, less
        // what it pushed: one value at most, or two for dup, which reads
        // the slot below. Depth grows by one at most per instruction, so
        // the walk meets the slot's depth before any lower one.
        if (after - (pushed ?? 1) <= slot)
        {
            return duplicates && Body.Instructions[index].Operation == CilOperation.Duplicate && after - 2 == slot
                ? Step.Pushed
                : Step.Lost;
        }
        after = stack.Length;
        return Step.Passed;
    }

    private enum Step
    {
        Pushed,
        Lost,
        Passed,
    }

    // Whether the instructions a branch skips to reach its target end in a throw
    // and work only on values they push themselves: none branches, and none
    // consumes below the depth the branch leaves.
    private bool ThrowsAbove(int branch, int target)
    {
        if (Body.Instructions[target - 1].Operation != CilOperation.Throw ||
            !Stacks.TryGetValue(Body.Instructions[branch + 1].Offset, out var start) ||
            !Stacks.TryGetValue(Body.Instructions[target - 1].Offset, out var thrown) || thrown.Length <= start.Length)
        {
            return false;
        }
        for (var index = branch + 1; index < target - 1; index++)
        {
            if (Body.Instructions[index].Operand is CilOperand.BranchTarget ||
                Pushed(Body.Instructions[index]) is not { } pushed ||
                !Stacks.TryGetValue(Body.Instructions[index + 1].Offset, out var next) ||
                next.Length - pushed < start.Length)
            {
                return false;
            }
        }
        return true;
    }

    // A branch. The walk meets only conditional ones, which may also fall through: the instruction after an unconditional
    // branch is reached only as a target, an entry the walk stops at first.
    private static bool IsBranch(CilInstruction instruction) => instruction.Operand is CilOperand.BranchTarget;

    // Whether a conditional branch's target, which only that branch reaches, runs
    // into a throw that works only on values it pushes itself, as ThrowsAbove asks
    // of the instructions a branch skips: nothing else enters on the way, nothing
    // branches, and nothing consumes below the depth the branch leaves.
    private bool TargetThrows(int branch)
    {
        if (Body.Instructions[branch].Operand is not CilOperand.BranchTarget { Offset: var offset } ||
            Indices().GetValueOrDefault(offset, -1) is var target && target < 0 ||
            !SoleBranches().TryGetValue(target, out var source) || source != branch ||
            !Stacks.TryGetValue(offset, out var start))
        {
            return false;
        }
        // The walk ends at the throw, a branch, or before the last instruction, and every instruction it passes is
        // reached on from the target, so the validator recorded its stack.
        for (var index = target; ; index++)
        {
            var instruction = Body.Instructions[index];
            if (index > target && _entries.Contains(instruction.Offset))
            {
                return false;
            }
            if (instruction.Operation == CilOperation.Throw)
            {
                return Stacks[instruction.Offset].Length > start.Length;
            }
            if (instruction.Operand is CilOperand.BranchTarget ||
                Pushed(instruction) is not { } pushed || index + 1 >= Body.Instructions.Length ||
                !Stacks.TryGetValue(Body.Instructions[index + 1].Offset, out var next) ||
                next.Length - pushed < start.Length)
            {
                return false;
            }
        }
    }

    // Each instruction's top producer, by its index. The walk keeps each stack slot's producer, the slots below the ones
    // it knows being unknown, so a deep stack costs nothing to forget: no producer is known for a slot at an entry, after
    // a conditional branch or after an instruction with no stack, where Find stops; an instruction keeps the slots below
    // the lowest one it may read or replace (it pushes one value at most when that is not certain) and produces the ones
    // above that it starts at or above, or all of them when it pushes one value, as Visit decides. The first instruction
    // starts fresh, so the one before an instruction the walk checks for a branch always exists. Each instruction adds
    // and removes as many slots as it pushes and reads, so the walk is linear in the body.
    private int?[] Tops()
    {
        var instructions = Body.Instructions;
        var tops = new int?[instructions.Length];
        var known = new List<int?>();
        var unknown = 0;
        var fresh = true;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (!Stacks.TryGetValue(instructions[index].Offset, out var stack))
            {
                fresh = true;
                continue;
            }
            var depth = stack.Length;
            if (fresh || _entries.Contains(instructions[index].Offset) || IsBranch(instructions[index - 1]))
            {
                known.Clear();
                unknown = depth;
            }
            tops[index] = depth > unknown ? known[depth - 1 - unknown] : null;
            if (index + 1 >= instructions.Length || !Stacks.TryGetValue(instructions[index + 1].Offset, out var next))
            {
                fresh = true;
                continue;
            }
            fresh = false;
            var pushed = Pushed(instructions[index]);
            var kept = Math.Clamp(next.Length - (pushed ?? 1), 0, depth);
            if (kept < unknown)
            {
                unknown = kept;
                known.Clear();
            }
            else
            {
                known.RemoveRange(kept - unknown, depth - kept);
            }
            for (var slot = kept; slot < next.Length; slot++) known.Add(slot >= depth || pushed == 1 ? index : null);
        }
        return tops;
    }

    private Dictionary<int, int> Indices()
    {
        if (_indices is not null) return _indices;
        _indices = [];
        for (var index = 0; index < Body.Instructions.Length; index++)
        {
            _indices[Body.Instructions[index].Offset] = index;
        }
        return _indices;
    }

    // Instructions that only one earlier branch reaches, by the branch's index:
    // the instruction before them cannot fall into them and nothing else
    // targets them.
    private Dictionary<int, int> SoleBranches()
    {
        if (_soleBranches is not null) return _soleBranches;
        var sources = new Dictionary<int, List<int>>();
        var indices = Indices();
        var excluded = new HashSet<int>();
        for (var index = 0; index < Body.Instructions.Length; index++)
        {
            if (Body.Instructions[index].Operand is CilOperand.BranchTarget { Offset: var target } &&
                indices.TryGetValue(target, out var targetIndex))
            {
                if (!sources.TryGetValue(targetIndex, out var list)) sources[targetIndex] = list = [];
                list.Add(index);
            }
        }
        foreach (var region in Body.ExceptionRegions)
        {
            int[] boundaries =
            [
                region.TryOffset, region.TryOffset + region.TryLength, region.HandlerOffset,
                region.HandlerOffset + region.HandlerLength, region.FilterOffset ?? -1,
            ];
            foreach (var boundary in boundaries)
            {
                if (indices.TryGetValue(boundary, out var boundaryIndex)) excluded.Add(boundaryIndex);
            }
        }
        _soleBranches = [];
        foreach (var (target, list) in sources)
        {
            if (list.Count == 1 && list[0] < target && target > 0 && !excluded.Contains(target) &&
                Body.Instructions[target - 1].Operation is CilOperation.Throw or CilOperation.Rethrow or
                    CilOperation.Branch or CilOperation.Return or CilOperation.Leave or CilOperation.EndFinally)
            {
                _soleBranches[target] = list[0];
            }
        }
        return _soleBranches;
    }

    // How many values an instruction pushes, where that is certain.
    internal static int? Pushed(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.Duplicate } => 2,
        { Operation: var operation } when PushNothing.Contains(operation) => 0,
        { Operation: var operation } when PushOne.Contains(operation) => 1,
        { Operation: CilOperation.NewObject } => 1,
        { Operation: CilOperation.Call or CilOperation.CallVirtual, Operand: CilOperand.MethodInstance method } =>
            method.Value.Signature.ReturnType == CliValueKind.Void ? 0 : 1,
        { Operation: CilOperation.CallIndirect, Operand: CilOperand.CallSite site } =>
            site.Signature.ReturnType == CliValueKind.Void ? 0 : 1,
        _ => null,
    };
}
