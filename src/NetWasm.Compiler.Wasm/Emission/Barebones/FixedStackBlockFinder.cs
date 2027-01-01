// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// A stackalloc of a constant size that runs at most once in a call needs no block of its own: its bytes are a part of the frame,
// so each call of a method that calls itself has them too. In a loop each run is a new block.
internal sealed class FixedStackBlockFinder(IValueLayoutProvider values, ICilTypeOperandResolver types) : IFixedStackBlockFinder
{
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly ICilTypeOperandResolver _types = types ?? throw new ArgumentNullException(nameof(types));

    // The frame has the block on every path. One that only some paths take costs the others no more stack than this.
    internal const int MaximumConditionalBytes = 1024;

    // What passes this is allocated where it runs, so that a program that asks for more than memory has fails there, as on .NET.
    internal const int MaximumBytes = 1 << 20;

    public ImmutableSortedDictionary<int, int> Find(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        // A catch may go back to before its try, which no block's exit shows.
        if (method.ExceptionGroups.Values.Any(static group => group.Clauses.Any(static clause =>
            clause.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter)))
            return ImmutableSortedDictionary<int, int>.Empty;
        var found = ImmutableSortedDictionary.CreateBuilder<int, int>();
        var conditional = 0;
        var total = 0;
        foreach (var block in method.Blocks.Values.OrderBy(static block => block.StartOffset))
        {
            for (var index = 0; index < block.Instructions.Length; index++)
            {
                if (block.Instructions[index].Operation != CilOperation.LocalAllocate ||
                    Size(method, block.Instructions, index) is not { } size || size > MaximumBytes - total || Repeats(method, block))
                    continue;
                if (block.Id != method.EntryBlock)
                {
                    if (size > MaximumConditionalBytes - conditional) continue;
                    conditional += size;
                }
                total += size;
                found.Add(block.Instructions[index].Offset, size);
            }
        }
        return found.ToImmutable();
    }

    private int? Size(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int allocation)
    {
        var end = allocation;
        return Value(method, instructions, ref end) is > 0 and var size ? (int)size : null;
    }

    // The constant that the instructions before `end` leave on the stack, which becomes their start: a number of bytes, or a number
    // of elements times their size.
    private long? Value(StructuredMethod method, ImmutableArray<CilInstruction> instructions, ref int end)
    {
        if (--end < 0) return null;
        switch (instructions[end])
        {
            case { Operation: CilOperation.ConvertNativeUInt or CilOperation.ConvertNativeInt }:
                return Value(method, instructions, ref end);
            case { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > 0 and var value } }:
                return value;
            case { Operation: CilOperation.SizeOf } element:
                return _values.GetValueLayout(_types.Resolve(element, method.Header.MethodInstance)).Size;
            case { Operation: CilOperation.MultiplyCheckedUnsigned }:
                var right = Value(method, instructions, ref end);
                var left = Value(method, instructions, ref end);
                return left * right is <= int.MaxValue and var product ? product : null;
            default:
                return null;
        }
    }

    private static bool Repeats(StructuredMethod method, StructuredBlockDefinition block)
    {
        var reached = new HashSet<StructuredBlockId>();
        var pending = new Stack<StructuredBlockId>(block.Exit.GetSuccessors());
        while (pending.TryPop(out var next))
        {
            if (next == block.Id) return true;
            if (!reached.Add(next)) continue;
            foreach (var successor in method.Blocks[next].Exit.GetSuccessors()) pending.Push(successor);
        }
        return false;
    }
}
