// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredTargetValidator : IStructuredTargetValidator
{
    public void Validate(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        RequireBlock(method.EntryBlock, method);
        foreach (var (key, block) in method.Blocks)
        {
            if (key != block.Id) throw new InvalidOperationException("A structured block key does not match its identity.");
            ValidateExit(block.Exit, method);
        }
        new Validation(method).Walk(method.Body, new Scope(null, 0, 0, []));
    }

    private static void ValidateExit(StructuredBlockExit exit, StructuredMethod method)
    {
        switch (exit)
        {
            case StructuredFallthroughExit { Target: { } target }:
                RequireBlock(target, method);
                break;
            case StructuredBranchExit branch:
                RequireBlock(branch.Target, method);
                break;
            case StructuredConditionalExit conditional:
                RequireBlock(conditional.WhenTaken, method);
                RequireBlock(conditional.WhenNotTaken, method);
                break;
            case StructuredLeaveExit leave:
                RequireBlock(leave.Target, method);
                break;
            case StructuredTerminalExit terminal when terminal.Instruction.Operation is not (
                    CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or
                    CilOperation.EndFinally or CilOperation.EndFilter):
                throw new InvalidOperationException("A structured terminal exit contains a non-terminal operation.");
        }
    }

    // What a region's code sees: the exception group whose code it is, how many loops and dispatchers enclose it, and
    // the labels it may branch to.
    private sealed record Scope(
        StructuredExceptionGroupId? ActiveGroup,
        int LoopDepth,
        int DispatcherDepth,
        ImmutableHashSet<StructuredBlockId> Labels);

    // The checks over the method's structured code, walked without recursion: an exception group's code is scheduled
    // where its region is, once per group and the form of the region that reaches it.
    private sealed class Validation(StructuredMethod method) : StructuredSequenceWalker<Scope>
    {
        private readonly HashSet<(
            StructuredExceptionGroupId Group,
            StructuredContinuationId? FallthroughContinuation,
            string DispatcherContinuations,
            bool HasLoop,
            bool HasDispatcher)> _visitedGroups = [];

        protected override void VisitLeaf(StructuredRegion region, Scope scope)
        {
            switch (region)
            {
                case StructuredCode code:
                    ValidateOccurrence(code.Occurrence, method, scope.ActiveGroup, allowConditional: false);
                    break;
                case StructuredLoopBreak when scope.LoopDepth == 0:
                    throw new InvalidOperationException("A structured loop break has no enclosing loop.");
                case StructuredLoopContinue when scope.LoopDepth == 0:
                    throw new InvalidOperationException("A structured loop continuation has no enclosing loop.");
                case StructuredLoopBreak or StructuredLoopContinue:
                    break;
                case StructuredDispatcherContinue continuation:
                    if (scope.DispatcherDepth == 0)
                        throw new InvalidOperationException("A dispatcher continuation has no enclosing dispatcher.");
                    RequireBlock(continuation.Target, method);
                    break;
                case StructuredExceptionRegion exception:
                    if (!method.ExceptionGroups.ContainsKey(exception.Group))
                        throw new InvalidOperationException("A structured exception region references an unknown group.");
                    ValidateContinuation(exception.FallthroughContinuation, exception.Group, method);
                    foreach (var continuation in exception.DispatcherContinuations)
                    {
                        ValidateContinuation(continuation, exception.Group, method);
                    }
                    if (exception.DispatcherContinuations.Count != 0 && scope.DispatcherDepth == 0)
                    {
                        throw new InvalidOperationException(
                            "An exception continuation routes through a dispatcher " +
                            "without an enclosing dispatcher.");
                    }
                    VisitGroup(
                        exception.Group,
                        exception.FallthroughContinuation,
                        exception.DispatcherContinuations,
                        scope.LoopDepth,
                        scope.DispatcherDepth);
                    break;
                case StructuredSwitch table:
                    // The head ends in its first case's test; every other chain block is a case's test or a pop.
                    ValidateOccurrence(table.Head, method, scope.ActiveGroup, allowConditional: true);
                    RequireConditional(table.Head.Block, method);
                    foreach (var block in table.Chain)
                    {
                        ValidateOccurrence(block, method, scope.ActiveGroup, allowConditional: true);
                    }
                    foreach (var target in table.Cases.Append(table.Default))
                    {
                        if (!scope.Labels.Contains(target))
                            throw new InvalidOperationException(
                                "A structured switch has no enclosing labeled block for a target.");
                    }
                    break;
                case StructuredLabelBranch branch:
                    if (!scope.Labels.Contains(branch.Target))
                        throw new InvalidOperationException(
                            "A structured label branch has no enclosing labeled block or loop for its target.");
                    break;
                default:
                    throw new InvalidOperationException($"Unknown structured region {region.GetType().Name}.");
            }
        }

        protected override void Enter(StructuredRegion region, Scope scope)
        {
            switch (region)
            {
                case StructuredIf conditional:
                    ValidateOccurrence(conditional.Condition, method, scope.ActiveGroup, allowConditional: true);
                    RequireConditional(conditional.Condition.Block, method);
                    break;
                case StructuredLoop loop:
                    if (loop.Condition is { } condition)
                    {
                        ValidateOccurrence(condition, method, scope.ActiveGroup, allowConditional: true);
                        RequireConditional(condition.Block, method);
                    }
                    else if (!loop.ContinueBody.Regions.IsEmpty || !loop.ExitBody.Regions.IsEmpty)
                    {
                        throw new InvalidOperationException("An unconditional structured loop has a continuation or exit body.");
                    }
                    break;
                case StructuredPostTestLoop loop:
                    ValidateOccurrence(loop.Condition, method, scope.ActiveGroup, allowConditional: true);
                    RequireConditional(loop.Condition.Block, method);
                    break;
                case StructuredLabeledBlock block:
                    // Leaving the body's end reaches Next's code, which follows.
                    RequireLabel(block.Next, block.Origin, method);
                    break;
                case StructuredLabeledLoop loop:
                    RequireLabel(loop.Header, loop.Origin, method);
                    RequireTransferAtEnd(loop.Body, method);
                    break;
                // A walk enters only a region with bodies, and the last kind of those is a dispatcher.
                default:
                    var dispatcher = (StructuredDispatcher)region;
                    var blocks = dispatcher.Blocks.Select(block => block.Occurrence.Block).ToHashSet();
                    var exits = dispatcher.Exits.Select(exit => exit.Target).ToHashSet();
                    if (dispatcher.EntryBlock is { } entry && !blocks.Contains(entry))
                        throw new InvalidOperationException("A dispatcher entry does not reference one of its blocks.");
                    foreach (var block in dispatcher.Blocks)
                    {
                        ValidateOccurrence(block.Occurrence, method, scope.ActiveGroup, allowConditional: true);
                        ValidateDispatcherTarget(block.WhenTrue, blocks, exits);
                        ValidateDispatcherTarget(block.WhenFalse, blocks, exits);
                    }
                    break;
            }
        }

        protected override Scope EnterBody(StructuredRegion region, int index, Scope scope)
        {
            switch (region)
            {
                // A loop's body and continue body are inside it; its exit body follows it.
                case StructuredLoop or StructuredPostTestLoop when index < 2:
                    return scope with { LoopDepth = scope.LoopDepth + 1 };
                case StructuredLabeledBlock block:
                    return scope with { Labels = scope.Labels.Add(block.Next) };
                case StructuredLabeledLoop loop:
                    return scope with { Labels = scope.Labels.Add(loop.Header) };
                case StructuredDispatcher dispatcher:
                    // An exit's code is emitted with the code around the dispatcher and sees its labels. A group's
                    // continuation dispatcher is built before the group is placed, so its exits branch to none
                    // (checked from its group).
                    RequireBlock(dispatcher.Exits[index].Target, method);
                    return scope with { DispatcherDepth = scope.DispatcherDepth + 1 };
                default:
                    return scope;
            }
        }

        private void VisitGroup(
            StructuredExceptionGroupId groupId,
            StructuredContinuationId? fallthroughContinuation,
            IReadOnlySet<StructuredContinuationId> dispatcherContinuations,
            int loopDepth,
            int dispatcherDepth)
        {
            if (!_visitedGroups.Add((
                    groupId,
                    fallthroughContinuation,
                    string.Join(',', dispatcherContinuations
                        .Select(continuation => continuation.Value)
                        .Order()),
                    loopDepth > 0,
                    dispatcherDepth > 0)))
            {
                return;
            }

            var group = method.ExceptionGroups[groupId];
            var inside = new Scope(groupId, 0, 0, []);
            foreach (var part in group.ProtectedParts)
            {
                switch (part)
                {
                    case StructuredExceptionCode code:
                        Schedule(code.Body, inside);
                        break;
                    case StructuredNestedExceptionGroup nested:
                        Schedule(() =>
                        {
                            if (!method.ExceptionGroups.ContainsKey(nested.Group))
                                throw new InvalidOperationException("A nested exception part references an unknown group.");
                            VisitGroup(nested.Group, null, new HashSet<StructuredContinuationId>(), 0, 0);
                        });
                        break;
                }
            }

            foreach (var clause in group.Clauses)
            {
                if (clause.FilterBody is not null)
                    Schedule(clause.FilterBody, inside);
                Schedule(clause.HandlerBody, inside);
                if (clause.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault)
                    Schedule(() => RequireEndFinallyAtEnd(clause.HandlerBody, method));
            }

            if (group.ContinuationDispatcher is null)
            {
                foreach (var continuation in group.NormalContinuations)
                {
                    if (continuation.Id == fallthroughContinuation ||
                        dispatcherContinuations.Contains(continuation.Id) ||
                        RoutesThroughParent(group, continuation, method))
                    {
                        continue;
                    }
                    Schedule(continuation.Body, new Scope(group.Parent, loopDepth, 0, []));
                }
            }

            if (group.ContinuationDispatcher is not null)
                Schedule(
                    new StructuredSequence([group.ContinuationDispatcher]),
                    new Scope(group.Parent, loopDepth, dispatcherDepth, []));
        }
    }

    // A finally or fault handler is left by falling out of its end: emission writes no branch for endfinally. So an
    // endfinally ends its handler, where falling out of it reaches the handler's end: the last region of the handler,
    // or of an if arm, a loop's exit body or a labeled loop's body that ends it. Falling out of a loop's body or
    // continuation loops back, and out of a labeled block's body reaches the block after it. A dispatcher branches
    // out of the handler on its own, and a nested exception region's parts are its own group's. The nested sequences
    // wait in a heap stack, each with whether falling out of it ends the handler.
    private static void RequireEndFinallyAtEnd(StructuredSequence handler, StructuredMethod method)
    {
        var pending = new Stack<(StructuredSequence Sequence, bool Ends)>();
        pending.Push((handler, true));
        while (pending.TryPop(out var current))
        {
            var (sequence, ends) = current;
            for (var index = 0; index < sequence.Regions.Length; index++)
            {
                var last = ends && index == sequence.Regions.Length - 1;
                switch (sequence.Regions[index])
                {
                    case StructuredCode code when !last &&
                        method.Blocks[code.Occurrence.Block].Exit is StructuredTerminalExit
                        {
                            Instruction.Operation: CilOperation.EndFinally,
                        }:
                        throw new InvalidOperationException("An endfinally does not end its handler.");
                    case StructuredIf conditional:
                        pending.Push((conditional.WhenTrue, last));
                        pending.Push((conditional.WhenFalse, last));
                        break;
                    case StructuredLoop loop:
                        pending.Push((loop.Body, false));
                        pending.Push((loop.ContinueBody, false));
                        pending.Push((loop.ExitBody, last));
                        break;
                    case StructuredPostTestLoop loop:
                        pending.Push((loop.Body, false));
                        pending.Push((loop.ContinueBody, false));
                        pending.Push((loop.ExitBody, last));
                        break;
                    case StructuredLabeledBlock block:
                        pending.Push((block.Body, false));
                        break;
                    case StructuredLabeledLoop loop:
                        pending.Push((loop.Body, last));
                        break;
                }
            }
        }
    }

    // Control leaving a labeled loop's end would leave the loop, so every
    // path through its body ends in a transfer.
    private static void RequireTransferAtEnd(StructuredSequence sequence, StructuredMethod method)
    {
        if (!EndsInTransfer(sequence, method))
            throw new InvalidOperationException("A labeled structured body can reach its end.");
    }

    // Whether every path out of the sequence's end transfers: its last region transfers, or is an if both of whose
    // arms end in a transfer, or a conditional loop whose exit body does and that no break leaves. The sequences
    // that must all end in a transfer wait in a heap stack.
    private static bool EndsInTransfer(StructuredSequence sequence, StructuredMethod method)
    {
        var pending = new Stack<StructuredSequence>();
        pending.Push(sequence);
        while (pending.TryPop(out var current))
        {
            if (current.Regions.IsEmpty)
            {
                return false;
            }

            switch (current.Regions[^1])
            {
                case StructuredLabelBranch or StructuredLoopBreak or StructuredLoopContinue or
                    StructuredDispatcherContinue or StructuredLabeledLoop or StructuredSwitch:
                    break;
                case StructuredCode code when method.Blocks[code.Occurrence.Block].Exit is StructuredTerminalExit:
                    break;
                case StructuredIf conditional:
                    pending.Push(conditional.WhenTrue);
                    pending.Push(conditional.WhenFalse);
                    break;
                // A break would leave it at its end; labeled structure has none.
                case StructuredLoop { Condition: not null } loop
                    when !ContainsBreak(loop.Body) && !ContainsBreak(loop.ContinueBody):
                    pending.Push(loop.ExitBody);
                    break;
                default:
                    return false;
            }
        }

        return true;
    }

    // Whether a break in the sequence leaves its loop: one in its code, its ifs' arms or its labeled bodies, but not
    // in a nested loop, which it would leave instead. The sequences to search wait in a heap stack.
    private static bool ContainsBreak(StructuredSequence sequence)
    {
        var pending = new Stack<StructuredSequence>();
        pending.Push(sequence);
        while (pending.TryPop(out var current))
        {
            foreach (var region in current.Regions)
            {
                switch (region)
                {
                    case StructuredLoopBreak:
                        return true;
                    case StructuredIf conditional:
                        pending.Push(conditional.WhenTrue);
                        pending.Push(conditional.WhenFalse);
                        break;
                    case StructuredLabeledBlock labeled:
                        pending.Push(labeled.Body);
                        break;
                    case StructuredLabeledLoop labeled:
                        pending.Push(labeled.Body);
                        break;
                }
            }
        }

        return false;
    }

    private static void ValidateDispatcherTarget(
        StructuredBlockId? target,
        HashSet<StructuredBlockId> blocks,
        HashSet<StructuredBlockId> exits)
    {
        if (target is { } value && !blocks.Contains(value) && !exits.Contains(value))
            throw new InvalidOperationException("A dispatcher transition has no block or exit.");
    }

    private static bool RoutesThroughParent(
        StructuredExceptionGroup group,
        StructuredExceptionContinuation continuation,
        StructuredMethod method) =>
        group.Parent is { } parent &&
        method.ExceptionGroups[parent].NormalContinuations.Any(candidate =>
            candidate.Target == continuation.Target);

    private static void ValidateOccurrence(
        StructuredBlockOccurrence occurrence,
        StructuredMethod method,
        StructuredExceptionGroupId? activeGroup,
        bool allowConditional)
    {
        var block = RequireBlock(occurrence.Block, method);
        if (!allowConditional && block.Exit is StructuredConditionalExit)
            throw new InvalidOperationException("A conditional block is not represented by a structured condition.");
        if (block.Exit is not StructuredLeaveExit leave)
        {
            if (occurrence.LeaveContinuation is not null)
                throw new InvalidOperationException("A non-leave block carries a leave continuation.");
            return;
        }
        if (occurrence.Role == StructuredBlockRole.RoutingReplica)
        {
            if (occurrence.LeaveContinuation is not null)
                throw new InvalidOperationException("A routing-only leave replica carries a continuation.");
            return;
        }
        if (activeGroup is null || occurrence.LeaveContinuation is null)
            throw new InvalidOperationException(
                $"Executing leave block {occurrence.Block.Value} ({occurrence.Role}) has no active structured continuation.");
        var continuation = method.ExceptionGroups[activeGroup.Value].NormalContinuations
            .SingleOrDefault(candidate => candidate.Id == occurrence.LeaveContinuation.Value)
            ?? throw new InvalidOperationException("An executing leave block references an unknown continuation.");
        if (continuation.Target != leave.Target)
            throw new InvalidOperationException("An executing leave continuation targets a different block.");
    }

    private static void ValidateContinuation(
        StructuredContinuationId? continuation,
        StructuredExceptionGroupId group,
        StructuredMethod method)
    {
        if (continuation is { } value &&
            !method.ExceptionGroups[group].NormalContinuations.Any(candidate => candidate.Id == value))
        {
            throw new InvalidOperationException("An exception fallthrough references an unknown continuation.");
        }
    }

    private static void RequireConditional(StructuredBlockId id, StructuredMethod method)
    {
        if (RequireBlock(id, method).Exit is not StructuredConditionalExit)
            throw new InvalidOperationException("A structured condition references a non-conditional block.");
    }

    // A label names a block of the method, or a copy of one that splitting an irreducible cycle made, which is
    // numbered apart from the method's blocks and names the block it copies.
    private static void RequireLabel(StructuredBlockId label, StructuredBlockId? origin, StructuredMethod method)
    {
        if (origin is not { } copied)
        {
            RequireBlock(label, method);
            return;
        }
        if (method.Blocks.ContainsKey(label))
            throw new InvalidOperationException("A copied block's label is the number of a block of the method.");
        RequireBlock(copied, method);
    }

    private static StructuredBlockDefinition RequireBlock(StructuredBlockId id, StructuredMethod method) =>
        method.Blocks.TryGetValue(id, out var block)
            ? block
            : throw new InvalidOperationException("Structured control flow references an unknown block.");

}
