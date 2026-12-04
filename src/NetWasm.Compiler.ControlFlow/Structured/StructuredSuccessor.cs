// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structured;

// Where control goes from a point of a structured method, as emission makes it go: into a block's code, nowhere (the
// end of protected code, of a labeled loop's body or of the method, which nothing reaches), or through a dispatcher's
// program counter. Some points are known only once a later part of the walk is: a loop's start is its body's entry.
internal abstract class StructuredSuccessor
{
    public static StructuredSuccessor Unreachable { get; } = new UnreachableSuccessor();

    // The block control enters, null where it enters none. The counter is the dispatcher program counter's value
    // where control leaves, which the end of a dispatcher exit's body dispatches on.
    public static StructuredBlockId? Resolve(StructuredSuccessor successor, StructuredBlockId? counter)
    {
        HashSet<PendingStructuredSuccessor>? seen = null;
        while (true)
        {
            switch (successor)
            {
                case BlockStructuredSuccessor block:
                    return block.Block;
                case PendingStructuredSuccessor pending:
                    // A start that leads back to itself before any code is a loop without code.
                    if (!(seen ??= []).Add(pending)) return null;
                    successor = pending.Target ?? Unreachable;
                    break;
                case RedispatchStructuredSuccessor redispatch:
                    if (counter is { } value && redispatch.Frame.Blocks.Contains(value)) return value;
                    successor = redispatch.Fallback;
                    break;
                case DispatchStructuredSuccessor dispatch:
                    counter = dispatch.Target;
                    successor = dispatch.Frame.Enter(dispatch.Target);
                    break;
                case CounterDispatchStructuredSuccessor counterDispatch:
                    if (counter is not { } current) return null;
                    successor = counterDispatch.Frame.Enter(current);
                    break;
                default:
                    return null;
            }
        }
    }

    private sealed class UnreachableSuccessor : StructuredSuccessor;
}

internal sealed class BlockStructuredSuccessor(StructuredBlockId block) : StructuredSuccessor
{
    public StructuredBlockId Block { get; } = block;
}

// A point whose successor a later part of the walk finds: a loop's start, a labeled loop's body, a dispatcher exit's
// body.
internal sealed class PendingStructuredSuccessor : StructuredSuccessor
{
    public StructuredSuccessor? Target { get; set; }
}

// The end of a dispatcher exit's body: the dispatcher's block the program counter names, else what follows the
// dispatcher.
internal sealed class RedispatchStructuredSuccessor(StructuredDispatcherFrame frame, StructuredSuccessor fallback)
    : StructuredSuccessor
{
    public StructuredDispatcherFrame Frame { get; } = frame;

    public StructuredSuccessor Fallback { get; } = fallback;
}

// The program counter set to Target, then the dispatcher's loop: Target's block, or its exit's body.
internal sealed class DispatchStructuredSuccessor(StructuredDispatcherFrame frame, StructuredBlockId target)
    : StructuredSuccessor
{
    public StructuredDispatcherFrame Frame { get; } = frame;

    public StructuredBlockId Target { get; } = target;
}

// A dispatcher without an entry block, which dispatches on the program counter as code before it left it.
internal sealed class CounterDispatchStructuredSuccessor(StructuredDispatcherFrame frame) : StructuredSuccessor
{
    public StructuredDispatcherFrame Frame { get; } = frame;
}

// A dispatcher's blocks and the entries of its exits' bodies, the first exit for a target being the one its test
// selects.
internal sealed class StructuredDispatcherFrame(
    ImmutableHashSet<StructuredBlockId> blocks,
    ImmutableDictionary<StructuredBlockId, PendingStructuredSuccessor> exits)
{
    public ImmutableHashSet<StructuredBlockId> Blocks { get; } = blocks;

    public ImmutableDictionary<StructuredBlockId, PendingStructuredSuccessor> Exits { get; } = exits;

    internal StructuredSuccessor Enter(StructuredBlockId target) =>
        Blocks.Contains(target) ? new BlockStructuredSuccessor(target)
        : Exits.TryGetValue(target, out var exit) ? exit
        : StructuredSuccessor.Unreachable;
}
