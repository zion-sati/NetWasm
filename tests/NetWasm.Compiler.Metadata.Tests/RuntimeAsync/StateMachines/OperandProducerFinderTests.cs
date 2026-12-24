// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class OperandProducerFinderTests
{
    private static int[]? Producers(CilMethodBody body) =>
        new OperandProducerFinder().Find(body, new CilStackDepthReader().Read(body)!);

    // The deepest operand: a call's or store's first, however many it takes.
    [Fact]
    public void AnInstructionsProducerPushedItsDeepestOperand() =>
        Assert.Equal([-1, -1, 0, 2, -1], Producers(Body((CilOperation.LoadInt32, Constant(1)), (CilOperation.LoadInt32, Constant(2)),
            (CilOperation.Add, None), (CilOperation.Pop, None), (CilOperation.Return, None)))!);

    // Paths that join with the same value keep its producer; with different values, the slot's producer is unknown.
    [Fact]
    public void AJoinKeepsAProducerBothPathsShare()
    {
        var shared = Producers(Body((CilOperation.LoadArgument, Slot(0)), (CilOperation.Duplicate, None),
            (CilOperation.BranchIfTrue, To(4)), (CilOperation.Nop, None), (CilOperation.Pop, None), (CilOperation.Return, None)))!;
        // dup pushes both copies, so the slot both paths keep is the dup's.
        Assert.Equal(1, shared[4]);

        var differing = Producers(Body((CilOperation.LoadArgument, Slot(0)), (CilOperation.BranchIfTrue, To(4)),
            (CilOperation.LoadInt32, Constant(1)), (CilOperation.Branch, To(5)), (CilOperation.LoadInt32, Constant(2)),
            (CilOperation.Pop, None), (CilOperation.Return, None)))!;
        Assert.Equal(-1, differing[5]);
    }

    // A filter and its handler start with the exception, which no instruction pushed; a finally with nothing.
    [Fact]
    public void HandlersStartWithAnExceptionNoInstructionPushed()
    {
        var body = Body((CilOperation.Nop, None), (CilOperation.Leave, To(8)), (CilOperation.Pop, None),
            (CilOperation.LoadInt32, Constant(1)), (CilOperation.EndFilter, None), (CilOperation.Pop, None),
            (CilOperation.Rethrow, None), (CilOperation.EndFinally, None), (CilOperation.Return, None)) with
        {
            ExceptionRegions =
            [
                new(CilExceptionRegionKind.Filter, 0, 2, 5, 2, null, 2),
                new(CilExceptionRegionKind.Finally, 0, 2, 7, 1, null, null),
            ],
        };

        var producers = Producers(body)!;

        Assert.Equal(-1, producers[2]);
        Assert.Equal(-1, producers[5]);
    }

    // A branch back that carries a value has no answer; one with an empty stack reaches a body whose values are unknown.
    [Fact]
    public void ABranchBackCarryingAValueHasNoProducers()
    {
        // The depths say what the body would carry (CilStackDepthReader itself gives up on such a body).
        Assert.Null(new OperandProducerFinder().Find(Body((CilOperation.LoadInt32, Constant(1)), (CilOperation.Branch, To(0))),
            new Dictionary<int, int> { [0] = 0, [1] = 1 }));

        var loop = Producers(Body((CilOperation.Branch, To(3)), (CilOperation.Nop, None), (CilOperation.Return, None),
            (CilOperation.Branch, To(1))))!;
        Assert.Equal([-1, -1, -1, -1], loop);

        // A loop body only a branch back reaches, with a value on the stack there.
        Assert.Null(new OperandProducerFinder().Find(Body((CilOperation.Branch, To(3)), (CilOperation.Pop, None),
            (CilOperation.Return, None), (CilOperation.LoadInt32, Constant(1)), (CilOperation.Branch, To(1))),
            new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 0, [3] = 0, [4] = 1 }));
    }

    // An instruction nothing reaches has no producers; a depth that pops past what the body pushed has no answer.
    [Fact]
    public void AnUnreachedInstructionOrAnInconsistentDepthHasNoProducers()
    {
        var unreached = Body((CilOperation.Return, None), (CilOperation.Pop, None));
        Assert.Equal(-1, new OperandProducerFinder().Find(unreached, new Dictionary<int, int> { [0] = 0 })![1]);

        var inconsistent = Body((CilOperation.Pop, None), (CilOperation.Return, None));
        Assert.Null(new OperandProducerFinder().Find(inconsistent, new Dictionary<int, int> { [0] = 1, [1] = 0 }));
    }

    [Fact]
    public void ABodyAndItsDepthsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("body", () => new OperandProducerFinder().Find(null!, new Dictionary<int, int>()));
        Assert.Throws<ArgumentNullException>("depths", () => new OperandProducerFinder().Find(Body((CilOperation.Return, None)), null!));
    }
}
