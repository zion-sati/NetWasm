// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static ExceptionGroupShapes;

public sealed class ExceptionGroupEnumeratorTests
{
    [Fact]
    public void EnumeratesParentsBeforeNestedGroupsThroughItsContract()
    {
        var child = Group(1, []);
        var parent = Group(0, [new StructuredNestedExceptionGroup(child.Id)]);
        var method = Method([parent, child], [parent.Id]);

        Assert.Equal([parent.Id, child.Id], Enumerator().Enumerate(method));
    }

    [Fact]
    public void EnumeratesEveryNestedStructuredSequenceLocationOnce()
    {
        var direct = Group(1, []);
        var whenTrue = Group(2, []);
        var whenFalse = Group(3, []);
        var loopBody = Group(4, []);
        var loopContinue = Group(5, []);
        var loopExit = Group(6, []);
        var postBody = Group(7, []);
        var postContinue = Group(8, []);
        var postExit = Group(9, []);
        var dispatcherExit = Group(10, []);
        var handler = Group(11, []);
        var filter = Group(12, []);
        var continuation = Group(13, []);
        var continuationDispatcherExit = Group(14, []);
        var labeledBlock = Group(15, []);
        var labeledLoop = Group(16, []);
        var sequence = new StructuredSequence(
        [
            new StructuredCode(Occurrence()),
            new StructuredExceptionRegion(direct.Id, new StructuredContinuationId(0)),
            new StructuredIf(
                Occurrence(),
                Sequence(whenTrue),
                Sequence(whenFalse)),
            new StructuredLoop(
                Occurrence(),
                true,
                Sequence(loopBody),
                Sequence(loopContinue),
                Sequence(loopExit)),
            new StructuredPostTestLoop(
                Sequence(postBody),
                Occurrence(),
                false,
                Sequence(postContinue),
                Sequence(postExit)),
            new StructuredDispatcher(
                null,
                [],
                [new StructuredDispatcherExit(
                    new StructuredBlockId(0),
                    Sequence(dispatcherExit))]),
            new StructuredLabeledBlock(new StructuredBlockId(0), Sequence(labeledBlock)),
            new StructuredLabeledLoop(new StructuredBlockId(0), Sequence(labeledLoop)),
        ]);
        var parent = Group(
            0,
            [new StructuredExceptionCode(sequence)],
            [
                Clause(CilExceptionRegionKind.Filter, Sequence(handler), Sequence(filter)),
                Clause(CilExceptionRegionKind.Catch, StructuredSequence.Empty, null),
            ],
            [new StructuredExceptionContinuation(
                new StructuredContinuationId(0),
                0,
                new StructuredBlockId(0),
                Sequence(continuation))],
            new StructuredDispatcher(
                null,
                [],
                [new StructuredDispatcherExit(
                    new StructuredBlockId(0),
                    Sequence(continuationDispatcherExit))]));

        var method = Method(
        [
            parent,
            direct,
            whenTrue,
            whenFalse,
            loopBody,
            loopContinue,
            loopExit,
            postBody,
            postContinue,
            postExit,
            dispatcherExit,
            handler,
            filter,
            continuation,
            continuationDispatcherExit,
            labeledBlock,
            labeledLoop,
        ],
        [parent.Id, direct.Id]);

        Assert.Equal(
            [
                parent.Id,
                direct.Id,
                whenTrue.Id,
                whenFalse.Id,
                loopBody.Id,
                loopContinue.Id,
                loopExit.Id,
                postBody.Id,
                postContinue.Id,
                postExit.Id,
                dispatcherExit.Id,
                labeledBlock.Id,
                labeledLoop.Id,
                handler.Id,
                filter.Id,
                continuation.Id,
                continuationDispatcherExit.Id,
            ],
            Enumerator().Enumerate(method));
    }

    [Fact]
    public void RejectsMissingReferencedGroups()
    {
        var missing = new StructuredExceptionGroupId(0);
        var method = Method([], [missing]);

        Assert.Throws<InvalidOperationException>(() =>
            Enumerator().Enumerate(method).ToArray());
    }

    [Fact]
    public void AGroupReachedTwiceIsEnumeratedOnce()
    {
        var shared = Group(1, []);
        var first = Group(0, [new StructuredNestedExceptionGroup(shared.Id), new StructuredNestedExceptionGroup(shared.Id)]);
        var method = Method([first, shared], [first.Id, shared.Id]);

        Assert.Equal([first.Id, shared.Id], Enumerator().Enumerate(method));
    }

    // The walk takes what the readers list, in the order they list it, and a group's code before the work behind it.
    [Fact]
    public void TheReadersWorkIsTakenInTheOrderTheyListIt()
    {
        var top = Group(0, []);
        var first = Group(1, []);
        var second = Group(2, []);
        var inSequence = Group(3, []);
        var topCode = new StructuredSequence([]);
        var groupCode = new GroupCode();
        groupCode.Reads[top.Id] = [ExceptionGroupWork.OfGroup(first.Id), ExceptionGroupWork.OfSequence(topCode), ExceptionGroupWork.OfGroup(second.Id)];
        var regions = new Regions();
        regions.Reads[topCode] = [ExceptionGroupWork.OfGroup(inSequence.Id)];
        var walk = new ExceptionGroupEnumerator(groupCode, regions);

        Assert.Equal(
            [top.Id, first.Id, inSequence.Id, second.Id],
            walk.Enumerate(Method([top, first, second, inSequence], [top.Id])));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new ExceptionGroupEnumerator(null!, new Regions()));
        Assert.Throws<ArgumentNullException>(() => new ExceptionGroupEnumerator(new GroupCode(), null!));
    }

    private sealed class GroupCode : IExceptionGroupCodeReader
    {
        public Dictionary<StructuredExceptionGroupId, IReadOnlyList<ExceptionGroupWork>> Reads { get; } = [];

        public IReadOnlyList<ExceptionGroupWork> Read(StructuredExceptionGroup group) =>
            Reads.TryGetValue(group.Id, out var work) ? work : [];
    }

    private sealed class Regions : ISequenceRegionReader
    {
        public Dictionary<StructuredSequence, IReadOnlyList<ExceptionGroupWork>> Reads { get; } =
            new(ReferenceEqualityComparer.Instance);

        public IReadOnlyList<ExceptionGroupWork> Read(StructuredSequence sequence) =>
            Reads.TryGetValue(sequence, out var work) ? work : [];
    }
}
