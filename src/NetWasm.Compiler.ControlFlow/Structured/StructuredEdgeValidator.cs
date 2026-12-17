// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

// Every edge of the control flow graph survives structuring: each block's code, wherever the structure places it,
// goes on to the block its exit names, as emission makes control go (the next region, a label, a loop's start or
// exit, a dispatcher's program counter, an exception region's continuation). A region that drops an edge, as an arm
// that comes out empty and falls into the loop's continue (#272), would otherwise run the wrong code without a sign.
// Leaves are checked through their exception continuations; returns, throws and endfinally have no successor.
internal sealed class StructuredEdgeValidator : IStructuredEdgeValidator
{
    private const int ReportedEdges = 8;

    public void Validate(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var walk = new Walk(method);
        walk.Run(method.Body);
        var dropped = walk.Dropped();
        if (dropped.Count != 0)
        {
            throw new InvalidOperationException(
                $"Structured control flow of '{method.Header.Method.Name}' does not keep its control flow graph's " +
                $"edges: {string.Join("; ", dropped.Take(ReportedEdges))}" +
                (dropped.Count > ReportedEdges ? $" and {dropped.Count - ReportedEdges} more." : "."));
        }
    }

    private sealed record LoopFrame(StructuredSuccessor Break, StructuredSuccessor Continue);

    // What a region's code sees around it: the innermost loop, the enclosing labels (which do not cross a dispatcher,
    // an exception region or its continuations), the innermost dispatcher, the program counter's value in a
    // dispatcher exit's body, and the exception group whose protected code or handler it is.
    private sealed record Context(
        LoopFrame? Loop,
        ImmutableDictionary<StructuredBlockId, StructuredSuccessor> Labels,
        StructuredDispatcherFrame? Dispatcher,
        StructuredBlockId? Counter,
        StructuredExceptionGroupId? Group)
    {
        public static Context Method { get; } = new(null, ImmutableDictionary<StructuredBlockId, StructuredSuccessor>.Empty,
            null, null, null);
    }

    // What a point reaches, against the block the graph says it reaches.
    private sealed record Expectation(string Source, StructuredBlockId Expected, StructuredSuccessor Actual,
        StructuredBlockId? Counter);

    // What a switch table's cases and default reach, against the blocks its decoded chain leaves for.
    private sealed record SwitchExpectation(StructuredBlockId Head, ImmutableHashSet<StructuredBlockId> Expected,
        ImmutableArray<StructuredSuccessor> Actual, StructuredBlockId? Counter);

    // The walk holds the structured code's nesting in a heap stack (HeapRecursion): each walk of a sequence or region
    // is an iterator that yields the walks it needs and reads what they reach from Reached.
    private sealed class Walk(StructuredMethod method)
    {
        private readonly HeapRecursion<StructuredSuccessor> _walks = new();
        private readonly List<Expectation> _expectations = [];
        private readonly List<SwitchExpectation> _switches = [];
        private readonly List<string> _dropped = [];
        private readonly Dictionary<StructuredExceptionGroupId, StructuredSuccessor> _groups = [];

        internal List<string> Dropped()
        {
            foreach (var expectation in _expectations)
            {
                var reached = StructuredSuccessor.Resolve(expectation.Actual, expectation.Counter);
                if (reached != expectation.Expected)
                {
                    _dropped.Add($"{expectation.Source} reaches {(reached is { } block ? $"block {block.Value}" : "nothing")} " +
                        $"instead of block {expectation.Expected.Value}");
                }
            }
            foreach (var table in _switches)
            {
                var reached = table.Actual.Select(actual => StructuredSuccessor.Resolve(actual, table.Counter)).ToHashSet();
                if (!reached.SetEquals(table.Expected.Select(target => (StructuredBlockId?)target)))
                {
                    _dropped.Add($"switch at block {table.Head.Value} reaches " +
                        $"[{string.Join(", ", reached.Select(block => block?.Value.ToString(CultureInfo.InvariantCulture) ?? "nothing").Order(StringComparer.Ordinal))}] " +
                        $"instead of [{string.Join(", ", table.Expected.Select(block => block.Value).Order())}]");
                }
            }
            return _dropped;
        }

        private StructuredSuccessor Reached => _walks.Result;

        internal void Run(StructuredSequence body) =>
            _walks.Run(Sequence(body, StructuredSuccessor.Unreachable, Context.Method));

        private static HeapCall<StructuredSuccessor> Call(IEnumerable<HeapCall<StructuredSuccessor>> walk) =>
            HeapCall.Call(walk);

        private static HeapCall<StructuredSuccessor> Return(StructuredSuccessor reached) => HeapCall.Return(reached);

        // A sequence's regions each go on to the next one's entry, and the last to what follows the sequence.
        private IEnumerable<HeapCall<StructuredSuccessor>> Sequence(
            StructuredSequence sequence,
            StructuredSuccessor next,
            Context context)
        {
            for (var index = sequence.Regions.Length - 1; index >= 0; index--)
            {
                yield return Call(Region(sequence.Regions[index], next, context));
                next = Reached;
            }
            yield return Return(next);
        }

        private IEnumerable<HeapCall<StructuredSuccessor>> Region(
            StructuredRegion region,
            StructuredSuccessor next,
            Context context)
        {
            switch (region)
            {
                case StructuredCode code:
                    Straight(code.Occurrence, next, context.Counter);
                    yield return Return(new BlockStructuredSuccessor(code.Occurrence.Block));
                    break;
                case StructuredIf conditional:
                    yield return Call(Sequence(conditional.WhenTrue, next, context));
                    var whenTrue = Reached;
                    yield return Call(Sequence(conditional.WhenFalse, next, context));
                    Conditional(conditional.Condition, whenTrue, Reached, context.Counter);
                    yield return Return(new BlockStructuredSuccessor(conditional.Condition.Block));
                    break;
                case StructuredLoop loop:
                    yield return Call(Loop(loop, next, context));
                    yield return Return(Reached);
                    break;
                case StructuredPostTestLoop loop:
                    yield return Call(PostTestLoop(loop, next, context));
                    yield return Return(Reached);
                    break;
                case StructuredLabeledBlock labeled:
                    yield return Call(Sequence(labeled.Body, next,
                        context with { Labels = context.Labels.SetItem(labeled.Next, next) }));
                    yield return Return(Reached);
                    break;
                case StructuredLabeledLoop labeled:
                    var start = new PendingStructuredSuccessor();
                    yield return Call(Sequence(labeled.Body, StructuredSuccessor.Unreachable,
                        context with { Labels = context.Labels.SetItem(labeled.Header, start) }));
                    start.Target = Reached;
                    yield return Return(start);
                    break;
                case StructuredLabelBranch branch:
                    yield return Return(context.Labels.GetValueOrDefault(branch.Target, StructuredSuccessor.Unreachable));
                    break;
                case StructuredLoopBreak:
                    yield return Return(context.Loop?.Break ?? StructuredSuccessor.Unreachable);
                    break;
                case StructuredLoopContinue:
                    yield return Return(context.Loop?.Continue ?? StructuredSuccessor.Unreachable);
                    break;
                case StructuredDispatcherContinue continuation:
                    yield return Return(context.Dispatcher is { } frame
                        ? new DispatchStructuredSuccessor(frame, continuation.Target)
                        : StructuredSuccessor.Unreachable);
                    break;
                case StructuredSwitch table:
                    Switch(table, context);
                    yield return Return(new BlockStructuredSuccessor(table.Head.Block));
                    break;
                case StructuredDispatcher dispatcher:
                    yield return Call(Dispatcher(dispatcher, next, context));
                    yield return Return(Reached);
                    break;
                case StructuredExceptionRegion exception:
                    yield return Call(Exception(exception, next, context));
                    yield return Return(Reached);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown structured region {region.GetType().Name}.");
            }
        }

        // A conditional loop tests at its start: the continuing arm runs the body, then the continue body, then the
        // start again; the other runs the exit body. A break leaves past the exit body, and a continue in the body
        // runs the continue body. An unconditional loop's start is its body's entry.
        private IEnumerable<HeapCall<StructuredSuccessor>> Loop(
            StructuredLoop loop,
            StructuredSuccessor next,
            Context context)
        {
            StructuredSuccessor start = loop.Condition is { } condition
                ? new BlockStructuredSuccessor(condition.Block)
                : new PendingStructuredSuccessor();
            yield return Call(Sequence(loop.ContinueBody, start, context with { Loop = new(next, start) }));
            var continuation = Reached;
            yield return Call(Sequence(loop.Body, continuation, context with { Loop = new(next, continuation) }));
            var body = Reached;
            yield return Call(Sequence(loop.ExitBody, next, context));
            var exit = Reached;
            if (loop.Condition is { } test)
            {
                Conditional(test, loop.ContinueWhenConditionTrue ? body : exit,
                    loop.ContinueWhenConditionTrue ? exit : body, context.Counter);
            }
            else
            {
                ((PendingStructuredSuccessor)start).Target = body;
            }
            yield return Return(start);
        }

        // A post-test loop runs its body, then tests: the continuing arm runs the continue body and starts the body
        // again, the other runs the exit body. A continue starts the body again; a break leaves past the exit body.
        private IEnumerable<HeapCall<StructuredSuccessor>> PostTestLoop(
            StructuredPostTestLoop loop,
            StructuredSuccessor next,
            Context context)
        {
            var start = new PendingStructuredSuccessor();
            var frame = new LoopFrame(next, start);
            yield return Call(Sequence(loop.ContinueBody, start, context with { Loop = frame }));
            var continuation = Reached;
            yield return Call(Sequence(loop.ExitBody, next, context));
            var exit = Reached;
            yield return Call(Sequence(loop.Body, new BlockStructuredSuccessor(loop.Condition.Block),
                context with { Loop = frame }));
            start.Target = Reached;
            Conditional(loop.Condition, loop.ContinueWhenConditionTrue ? continuation : exit,
                loop.ContinueWhenConditionTrue ? exit : continuation, context.Counter);
            yield return Return(start);
        }

        // The table's targets, each the enclosing labeled block's continuation, are the blocks the decoded cases'
        // tests (the head and the chain) leave the chain for. The tests only go forward from the head, so a test's edge
        // back to the head is a case's: the case continues a loop whose header is the switch. A case's label may be such
        // a loop's start, known only once the walk has passed the loop, so the cases resolve after the walk.
        private void Switch(StructuredSwitch table, Context context)
        {
            var head = table.Head.Block;
            var chain = table.Chain.Select(occurrence => occurrence.Block).Prepend(head).ToHashSet();
            var expected = chain
                .SelectMany(block => Targets(method.Blocks[block].Exit))
                .Where(target => target == head || !chain.Contains(target))
                .ToImmutableHashSet();
            _switches.Add(new(head, expected,
                [.. table.Cases.Append(table.Default)
                    .Select(target => context.Labels.GetValueOrDefault(target, StructuredSuccessor.Unreachable))],
                context.Counter));
        }

        // A dispatcher block sets the program counter to its successor (each arm's, for a condition) and loops; the
        // counter selects a block or an exit, whose body's end dispatches again if the counter names a block, and
        // otherwise leaves the dispatcher.
        private IEnumerable<HeapCall<StructuredSuccessor>> Dispatcher(
            StructuredDispatcher dispatcher,
            StructuredSuccessor next,
            Context context)
        {
            var exits = ImmutableDictionary.CreateBuilder<StructuredBlockId, PendingStructuredSuccessor>();
            foreach (var exit in dispatcher.Exits) exits.TryAdd(exit.Target, new PendingStructuredSuccessor());
            var frame = new StructuredDispatcherFrame(
                [.. dispatcher.Blocks.Select(block => block.Occurrence.Block)], exits.ToImmutable());
            foreach (var block in dispatcher.Blocks)
            {
                if (block.WhenFalse is { } whenFalse)
                {
                    Conditional(block.Occurrence, Transfer(frame, block.WhenTrue), Transfer(frame, whenFalse),
                        context.Counter);
                }
                else
                {
                    Straight(block.Occurrence, Transfer(frame, block.WhenTrue), context.Counter);
                }
            }
            // An exit's code is emitted with the code around the dispatcher and sees its labels.
            var exitContext = context with { Dispatcher = frame };
            foreach (var exit in dispatcher.Exits)
            {
                yield return Call(Sequence(exit.Body, new RedispatchStructuredSuccessor(frame, next),
                    exitContext with { Counter = exit.Target }));
                frame.Exits[exit.Target].Target ??= Reached;
            }
            yield return Return(dispatcher.EntryBlock is { } entryBlock
                ? new DispatchStructuredSuccessor(frame, entryBlock)
                : new CounterDispatchStructuredSuccessor(frame));
        }

        private static StructuredSuccessor Transfer(StructuredDispatcherFrame frame, StructuredBlockId? target) =>
            target is { } value ? new DispatchStructuredSuccessor(frame, value) : StructuredSuccessor.Unreachable;

        // An exception region is entered at its protected code. A leave selects one of its continuations: the
        // fallthrough continuation goes on to what follows the region, one routed through the enclosing dispatcher sets
        // its program counter, one the enclosing group shares is that group's to check, and the others run their bodies.
        // A group with a continuation dispatcher sets that dispatcher's counter to every continuation's target instead.
        private IEnumerable<HeapCall<StructuredSuccessor>> Exception(
            StructuredExceptionRegion region,
            StructuredSuccessor next,
            Context context)
        {
            var group = method.ExceptionGroups[region.Group];
            yield return Call(Group(group));
            var entry = Reached;
            for (var index = 0; index < group.NormalContinuations.Length; index++)
            {
                var continuation = group.NormalContinuations[index];
                var counter = context.Counter;
                StructuredSuccessor reached;
                if (group.ContinuationDispatcher is not null)
                {
                    reached = next;
                    counter = continuation.Target;
                }
                else if (index == region.FallthroughContinuation?.Value)
                {
                    reached = next;
                }
                else if (region.DispatcherContinuations.Contains(new(index)))
                {
                    reached = context.Dispatcher is { } frame
                        ? new DispatchStructuredSuccessor(frame, continuation.Target)
                        : StructuredSuccessor.Unreachable;
                }
                else if (context.Group is { } parent &&
                    method.ExceptionGroups[parent].NormalContinuations.Any(shared => shared.Target == continuation.Target))
                {
                    continue;
                }
                else
                {
                    yield return Call(Sequence(continuation.Body, next, context with
                    {
                        Labels = ImmutableDictionary<StructuredBlockId, StructuredSuccessor>.Empty,
                        Dispatcher = null,
                    }));
                    reached = Reached;
                }
                _expectations.Add(new($"continuation {index} of exception group {group.Id.Value}", continuation.Target,
                    reached, counter));
            }
            yield return Return(entry);
        }

        // A group's protected parts follow one another, and the last one's end is never reached (protected code is
        // left only by leave or by an exception); its handlers end in leave, endfinally, endfilter or a throw. Both are
        // the same wherever the group's region is, so they are walked once.
        private IEnumerable<HeapCall<StructuredSuccessor>> Group(StructuredExceptionGroup group)
        {
            if (_groups.TryGetValue(group.Id, out var known))
            {
                yield return Return(known);
                yield break;
            }
            // A group inside itself would never end the walk; its entry is then the code that leads back to it.
            var placeholder = new PendingStructuredSuccessor();
            _groups[group.Id] = placeholder;
            var inside = Context.Method with { Group = group.Id };
            var next = StructuredSuccessor.Unreachable;
            for (var index = group.ProtectedParts.Length - 1; index >= 0; index--)
            {
                yield return Call(group.ProtectedParts[index] switch
                {
                    StructuredExceptionCode code => Sequence(code.Body, next, inside),
                    StructuredNestedExceptionGroup nested => Exception(new(nested.Group, null), next, inside),
                    var part => throw new InvalidOperationException($"Unknown exception part {part.GetType().Name}."),
                });
                next = Reached;
            }
            foreach (var clause in group.Clauses)
            {
                if (clause.FilterBody is { } filter)
                {
                    yield return Call(Sequence(filter, StructuredSuccessor.Unreachable, inside));
                }
                yield return Call(Sequence(clause.HandlerBody, StructuredSuccessor.Unreachable, inside));
            }
            placeholder.Target = next;
            yield return Return(placeholder);
        }

        // A block of straight code goes on to the next point.
        private void Straight(StructuredBlockOccurrence occurrence, StructuredSuccessor next, StructuredBlockId? counter)
        {
            foreach (var target in Targets(method.Blocks[occurrence.Block].Exit))
            {
                _expectations.Add(new($"block {occurrence.Block.Value}", target, next, counter));
            }
        }

        // A condition block goes to the true arm when its condition holds: every conditional branch but brfalse jumps
        // when it holds.
        private void Conditional(StructuredBlockOccurrence occurrence, StructuredSuccessor whenTrue,
            StructuredSuccessor whenFalse, StructuredBlockId? counter)
        {
            // StructuredTargetValidator, which runs first, rejects a condition that ends in anything else.
            var exit = (StructuredConditionalExit)method.Blocks[occurrence.Block].Exit;
            var jumpsWhenTrue = exit.Condition.Operation != CilOperation.BranchIfFalse;
            _expectations.Add(new($"block {occurrence.Block.Value} when its condition holds",
                jumpsWhenTrue ? exit.WhenTaken : exit.WhenNotTaken, whenTrue, counter));
            _expectations.Add(new($"block {occurrence.Block.Value} when its condition fails",
                jumpsWhenTrue ? exit.WhenNotTaken : exit.WhenTaken, whenFalse, counter));
        }

        // The blocks an exit goes on to in straight code; a leave's are its continuation's.
        private static IEnumerable<StructuredBlockId> Targets(StructuredBlockExit exit) => exit switch
        {
            StructuredFallthroughExit { Target: { } target } => [target],
            StructuredBranchExit branch => [branch.Target],
            StructuredConditionalExit conditional => [conditional.WhenTaken, conditional.WhenNotTaken],
            _ => [],
        };
    }
}
