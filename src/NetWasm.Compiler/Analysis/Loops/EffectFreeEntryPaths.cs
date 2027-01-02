// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The instructions on a path from the entry to a point, and what they may do: compute, read locals, arguments, fields,
// array elements and memory through addresses, branch, store locals, and throw. A store anywhere else, a call (but
// Unsafe.Add, which computes an address), an allocation and a static field access (which may run a class constructor)
// are effects. Running such a path again reads the same state, since nothing on it wrote any, and computes the same
// values: where it threw, it never reached the point. Blocks that cannot reach the point (a bounds check's throw) do not
// count. A method with protected regions is left alone, as the loop versioners leave it.
internal sealed class EffectFreeEntryPaths(IControlFlowGraphBuilder graphs, IRuntimeIntrinsicRegistry intrinsics) : IEffectFreeEntryPaths
{
    private static readonly FrozenSet<CilOperation> Reads = new[]
    {
        CilOperation.Nop, CilOperation.LoadArgument, CilOperation.LoadArgumentAddress, CilOperation.LoadLocal,
        CilOperation.LoadLocalAddress, CilOperation.StoreLocal, CilOperation.LoadInt32, CilOperation.LoadInt64,
        CilOperation.LoadFloat32, CilOperation.LoadFloat64, CilOperation.LoadVector128, CilOperation.LoadNull, CilOperation.LoadString,
        CilOperation.Duplicate, CilOperation.Pop, CilOperation.LoadField, CilOperation.LoadFieldAddress, CilOperation.LoadObject,
        CilOperation.SizeOf, CilOperation.DefaultValue, CilOperation.Add, CilOperation.Subtract, CilOperation.Multiply,
        CilOperation.BitwiseAnd, CilOperation.BitwiseOr, CilOperation.BitwiseXor, CilOperation.ShiftLeft,
        CilOperation.ShiftRightSigned, CilOperation.ShiftRightUnsigned, CilOperation.Negate, CilOperation.OnesComplement,
        CilOperation.AddChecked, CilOperation.AddCheckedUnsigned, CilOperation.SubtractChecked,
        CilOperation.SubtractCheckedUnsigned, CilOperation.MultiplyChecked, CilOperation.MultiplyCheckedUnsigned,
        CilOperation.Divide, CilOperation.DivideUnsigned, CilOperation.Remainder, CilOperation.RemainderUnsigned,
        CilOperation.ConvertInt32, CilOperation.ConvertInt32Unsigned, CilOperation.ConvertInt64,
        CilOperation.ConvertInt64Unsigned, CilOperation.ConvertNativeInt, CilOperation.ConvertNativeUInt,
        CilOperation.ConvertFloat32, CilOperation.ConvertFloat64, CilOperation.ConvertFloatUnsigned, CilOperation.CheckFinite,
        CilOperation.ConvertNumeric, CilOperation.CompareEqual, CilOperation.CompareGreaterThanSigned,
        CilOperation.CompareGreaterThanUnsigned, CilOperation.CompareLessThanSigned, CilOperation.CompareLessThanUnsigned,
        CilOperation.Branch, CilOperation.BranchIfTrue, CilOperation.BranchIfFalse, CilOperation.BranchIfEqual,
        CilOperation.BranchIfNotEqual, CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanUnsigned,
        CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned,
        CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanUnsigned, CilOperation.BranchIfLessThanOrEqualSigned,
        CilOperation.BranchIfLessThanOrEqualUnsigned, CilOperation.Switch, CilOperation.LoadArrayLength,
        CilOperation.LoadArrayElement, CilOperation.LoadArrayElementReference, CilOperation.LoadArrayElementAddress,
        CilOperation.LoadRectangularArrayElement, CilOperation.LoadRectangularArrayElementAddress, CilOperation.CastClass,
        CilOperation.IsInstance, CilOperation.Unbox, CilOperation.UnboxAny, CilOperation.Volatile, CilOperation.Readonly,
        CilOperation.Unaligned, CilOperation.Select, CilOperation.ShuffleConstant, CilOperation.ShufflePairConstant,
        CilOperation.LoadStaticDataElement,
    }.ToFrozenSet();

    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool Reach(CilMethodBody body, IReadOnlyList<int> indices)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(indices);
        if (!body.ExceptionRegions.IsEmpty) return false;
        var graph = _graphs.Build(body);
        var blockOf = new int[body.Instructions.Length];
        var start = new Dictionary<int, int>();
        foreach (var block in graph.Blocks)
        {
            var first = CilInstructionIndex.Of(body.Instructions, block.Instructions[0]);
            start[block.Index] = first;
            for (var index = first; index < first + block.Instructions.Length; index++) blockOf[index] = block.Index;
        }
        // Each block that can reach a point, and how far into it: a point's own block up to the point, unless a path
        // reaches it again from within (a loop), and every block a path to it passes in full.
        var through = new Dictionary<int, int>();
        var pending = new Stack<int>();
        foreach (var index in indices)
        {
            var block = blockOf[index];
            through[block] = Math.Max(through.GetValueOrDefault(block, start[block]), index);
            pending.Push(block);
        }
        var passed = new HashSet<int>();
        while (pending.TryPop(out var block))
        {
            foreach (var predecessor in graph.Predecessors[block])
            {
                if (!graph.ReachableBlocks.Contains(predecessor) || !passed.Add(predecessor)) continue;
                through[predecessor] = start[predecessor] + graph.GetBlock(predecessor).Instructions.Length;
                pending.Push(predecessor);
            }
        }
        return through.All(pair => Enumerable.Range(start[pair.Key], pair.Value - start[pair.Key])
            .All(index => Free(body.Instructions[index])));
    }

    private bool Free(CilInstruction instruction) => Reads.Contains(instruction.Operation) ||
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance } &&
        _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic) &&
        intrinsic == RuntimeIntrinsic.UnsafeAdd;
}
