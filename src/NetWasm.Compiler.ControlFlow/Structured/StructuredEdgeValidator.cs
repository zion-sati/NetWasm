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
        walk.Sequence(method.Body, StructuredSuccessor.Unreachable, Context.Method);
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

    private sealed class Walk(StructuredMethod method)
    {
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

        // A sequence's regions each go on to the next one's entry, and the last to what follows the sequence.
        internal StructuredSuccessor Sequence(StructuredSequence sequence, StructuredSuccessor next, Context context)
        {
            for (var index = sequence.Regions.Length - 1; index >= 0; index--)
            {
                next = Region(sequence.Regions[index], next, context);
            }
            return next;
        }

        private StructuredSuccessor Region(StructuredRegion region, StructuredSuccessor next, Context context)
        {
            switch (region)
            {
                case StructuredCode code:
                    Straight(code.Occurrence, next, context.Counter);
                    return new BlockStructuredSuccessor(code.Occurrence.Block);
                case StructuredIf conditional:
                    Conditional(conditional.Condition, Sequence(conditional.WhenTrue, next, context),
                        Sequence(conditional.WhenFalse, next, context), context.Counter);
                    return new BlockStructuredSuccessor(conditional.Condition.Block);
                case StructuredLoop loop:
                    return Loop(loop, next, context);
                case StructuredPostTestLoop loop:
                    return PostTestLoop(loop, next, context);
                case StructuredLabeledBlock labeled:
                    return Sequence(labeled.Body, next, context with { Labels = context.Labels.SetItem(labeled.Next, next) });
                case StructuredLabeledLoop labeled:
                    var start = new PendingStructuredSuccessor();
                    start.Target = Sequence(labeled.Body, StructuredSuccessor.Unreachable,
                        context with { Labels = context.Labels.SetItem(labeled.Header, start) });
                    return start;
                case StructuredLabelBranch branch:
                    return context.Labels.GetValueOrDefault(branch.Target, StructuredSuccessor.Unreachable);
                case StructuredLoopBreak:
                    return context.Loop?.Break ?? StructuredSuccessor.Unreachable;
                case StructuredLoopContinue:
                    return context.Loop?.Continue ?? StructuredSuccessor.Unreachable;
                case StructuredDispatcherContinue continuation:
                    return context.Dispatcher is { } frame
                        ? new DispatchStructuredSuccessor(frame, continuation.Target)
                        : StructuredSuccessor.Unreachable;
                case StructuredSwitch table:
                    Switch(table, context);
                    return new BlockStructuredSuccessor(table.Head.Block);
                case StructuredDispatcher dispatcher:
                    return Dispatcher(dispatcher, next, context);
                case StructuredExceptionRegion exception:
                    return Exception(exception, next, context);
                default:
                    throw new InvalidOperationException($"Unknown structured region {region.GetType().Name}.");
            }
        }

        // A conditional loop tests at its start: the continuing arm runs the body, then the continue body, then the
        // start again; the other runs the exit body. A break leaves past the exit body, and a continue in the body
        // runs the continue body. An unconditional loop's start is its body's entry.
        private StructuredSuccessor Loop(StructuredLoop loop, StructuredSuccessor next, Context context)
        {
            StructuredSuccessor start = loop.Condition is { } condition
                ? new BlockStructuredSuccessor(condition.Block)
                : new PendingStructuredSuccessor();
            var continuation = Sequence(loop.ContinueBody, start, context with { Loop = new(next, start) });
            var body = Sequence(loop.Body, continuation, context with { Loop = new(next, continuation) });
            var exit = Sequence(loop.ExitBody, next, context);
            if (loop.Condition is { } test)
            {
                Conditional(test, loop.ContinueWhenConditionTrue ? body : exit,
                    loop.ContinueWhenConditionTrue ? exit : body, context.Counter);
            }
            else
            {
                ((PendingStructuredSuccessor)start).Target = body;
            }
            return start;
        }

        // A post-test loop runs its body, then tests: the continuing arm runs the continue body and starts the body
        // again, the other runs the exit body. A continue starts the body again; a break leaves past the exit body.
        private PendingStructuredSuccessor PostTestLoop(StructuredPostTestLoop loop, StructuredSuccessor next, Context context)
        {
            var start = new PendingStructuredSuccessor();
            var frame = new LoopFrame(next, start);
            var continuation = Sequence(loop.ContinueBody, start, context with { Loop = frame });
            var exit = Sequence(loop.ExitBody, next, context);
            start.Target = Sequence(loop.Body, new BlockStructuredSuccessor(loop.Condition.Block), context with { Loop = frame });
            Conditional(loop.Condition, loop.ContinueWhenConditionTrue ? continuation : exit,
                loop.ContinueWhenConditionTrue ? exit : continuation, context.Counter);
            return start;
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
        private StructuredSuccessor Dispatcher(StructuredDispatcher dispatcher, StructuredSuccessor next, Context context)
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
                var entry = Sequence(exit.Body, new RedispatchStructuredSuccessor(frame, next),
                    exitContext with { Counter = exit.Target });
                frame.Exits[exit.Target].Target ??= entry;
            }
            return dispatcher.EntryBlock is { } entryBlock
                ? new DispatchStructuredSuccessor(frame, entryBlock)
                : new CounterDispatchStructuredSuccessor(frame);
        }

        private static StructuredSuccessor Transfer(StructuredDispatcherFrame frame, StructuredBlockId? target) =>
            target is { } value ? new DispatchStructuredSuccessor(frame, value) : StructuredSuccessor.Unreachable;

        // An exception region is entered at its protected code. A leave selects one of its continuations: the
        // fallthrough continuation goes on to what follows the region, one routed through the enclosing dispatcher sets
        // its program counter, one the enclosing group shares is that group's to check, and the others run their bodies.
        // A group with a continuation dispatcher sets that dispatcher's counter to every continuation's target instead.
        private StructuredSuccessor Exception(StructuredExceptionRegion region, StructuredSuccessor next, Context context)
        {
            var group = method.ExceptionGroups[region.Group];
            var entry = Group(group);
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
                    reached = Sequence(continuation.Body, next, context with
                    {
                        Labels = ImmutableDictionary<StructuredBlockId, StructuredSuccessor>.Empty,
                        Dispatcher = null,
                    });
                }
                _expectations.Add(new($"continuation {index} of exception group {group.Id.Value}", continuation.Target,
                    reached, counter));
            }
            return entry;
        }

        // A group's protected parts follow one another, and the last one's end is never reached (protected code is
        // left only by leave or by an exception); its handlers end in leave, endfinally, endfilter or a throw. Both are
        // the same wherever the group's region is, so they are walked once.
        private StructuredSuccessor Group(StructuredExceptionGroup group)
        {
            if (_groups.TryGetValue(group.Id, out var known)) return known;
            // A group inside itself would never end the walk; its entry is then the code that leads back to it.
            var placeholder = new PendingStructuredSuccessor();
            _groups[group.Id] = placeholder;
            var inside = Context.Method with { Group = group.Id };
            var next = StructuredSuccessor.Unreachable;
            for (var index = group.ProtectedParts.Length - 1; index >= 0; index--)
            {
                next = group.ProtectedParts[index] switch
                {
                    StructuredExceptionCode code => Sequence(code.Body, next, inside),
                    StructuredNestedExceptionGroup nested => Exception(new(nested.Group, null), next, inside),
                    var part => throw new InvalidOperationException($"Unknown exception part {part.GetType().Name}."),
                };
            }
            foreach (var clause in group.Clauses)
            {
                if (clause.FilterBody is { } filter) Sequence(filter, StructuredSuccessor.Unreachable, inside);
                Sequence(clause.HandlerBody, StructuredSuccessor.Unreachable, inside);
            }
            placeholder.Target = next;
            return placeholder;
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
