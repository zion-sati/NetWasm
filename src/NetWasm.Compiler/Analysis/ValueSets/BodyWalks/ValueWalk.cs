// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// The state of one body's walk: the block it is in, the symbolic stack there, and what each block adds so far.
internal sealed class ValueWalk(ManagedMethodBody body, TrackedVariables variables)
{
    private readonly List<ValueSlot> _stack = [];
    private int _identity;

    internal ManagedMethodBody Body { get; } = body;

    internal ControlFlowGraph Graph => Body.ControlFlow.Graph;

    internal string Method => Body.Method.CanonicalName;

    internal TrackedVariables Variables { get; } = variables;

    internal ValueBlockParts[] Blocks { get; } = [.. body.ControlFlow.Graph.Blocks.Select(static _ => new ValueBlockParts())];

    internal int Block { get; private set; }

    internal ValueBlockParts Parts => Blocks[Block];

    internal ValuePartFacts Facts => Parts.Current;

    internal int Height => _stack.Count;

    internal ValueSlot Top => _stack[^1];

    // The value under as many others.
    internal ValueSlot Below(int others) => _stack[^(others + 1)];

    internal void Enter(int block)
    {
        Block = block;
        _stack.Clear();
    }

    internal void Leave() => Parts.Left = [.. _stack];

    internal void Push(ValueSlot slot) => _stack.Add(slot);

    // Pushes a value no other slot holds.
    internal void Push(ValueSource source) => _stack.Add(New(source));

    internal ValueSlot Pop()
    {
        var slot = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        return slot;
    }

    // The top value, which goes where the walk does not follow an address.
    internal ValueSource Take()
    {
        var slot = Pop();
        Escape(Block, slot);
        return slot.Source;
    }

    internal ValueSlot New(ValueSource source) => new(source, ++_identity);

    // The slot after a step. Where the analysis cannot follow the step, what is left is another value: a test of it says
    // nothing it could tell of the one before.
    internal ValueSlot After(ValueSlot slot, ValueTransform step) => slot.Source.Then(step) is { } source
        ? slot with { Source = source, Constant = null }
        : New(ValueSource.Any("arithmetic")) with { Address = slot.Address };

    // Pushes the value the edges give, one or another.
    internal void Join(CilInstruction instruction, params ReadOnlySpan<ValueEdge> edges)
    {
        var node = new ValueNodeKey(ValueNodeKind.Joined, Method, instruction.Offset);
        foreach (var edge in edges) Facts.Edges.Add(edge with { Target = node });
        Push(ValueSource.Of(node));
    }

    // An address that goes where the walk does not follow it lets anything be written to its field.
    internal void Escape(int block, ValueSlot slot)
    {
        if (slot.Address is { } address) Blocks[block].Current.Edges.Add(new(ValueSource.Any("a field whose address is taken"), address));
    }
}
