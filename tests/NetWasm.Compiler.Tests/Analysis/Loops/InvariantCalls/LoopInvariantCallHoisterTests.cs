// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class LoopInvariantCallHoisterTests
{
    private sealed class PureSqrts : IPureCallResolver
    {
        public int Asked { get; private set; }

        public MethodInstanceModel? Resolve(CilInstruction instruction)
        {
            Asked++;
            return instruction.Operation == CilOperation.Call ? Sqrt : null;
        }
    }

    private sealed class FixedLoops(params RoslynLoop[] loops) : IRoslynLoopFinder
    {
        public int Asked { get; private set; }

        public IReadOnlyList<RoslynLoop> Find(MethodBranchLayout layout)
        {
            Asked++;
            return loops;
        }
    }

    private sealed class RecordingHoister(Action<CallHoistingState, int>? act = null) : ILoopCallHoister
    {
        public List<(int Jump, int End)> Hoisted { get; } = [];

        public void Hoist(CallHoistingState state, int jump, int end)
        {
            Hoisted.Add((jump, end));
            act?.Invoke(state, jump);
        }
    }

    private static readonly CilMethodBody Body = Loop([Arg(0), Call(Sqrt)]);

    private static LoopInvariantCallHoister Create(IPureCallResolver pure, IRoslynLoopFinder loops, ILoopCallHoister hoister, bool enabled = true) =>
        new(pure, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), loops, new BranchLandingCounter(), hoister, new AddressTakenVariableFinder(), enabled);

    [Fact]
    public void ADisabledHoisterLeavesTheBodyAloneWithoutLookingAtIt()
    {
        var pure = new PureSqrts();
        var loops = new FixedLoops();

        Assert.Same(Body, Create(pure, loops, new RecordingHoister(), enabled: false).Rewrite(Body));
        Assert.Equal(0, pure.Asked);
        Assert.Equal(0, loops.Asked);
    }

    [Fact]
    public void ABodyWithNoPureCallIsLeftAloneWithoutLookingForLoops()
    {
        var loops = new FixedLoops();
        var body = Loop([Arg(0)]);

        Assert.Same(body, Create(new PureSqrts(), loops, new RecordingHoister()).Rewrite(body));
        Assert.Equal(0, loops.Asked);
    }

    [Fact]
    public void EachLoopIsGivenToTheLoopHoisterInTheOrderTheyAreFound()
    {
        var hoister = new RecordingHoister();

        Create(new PureSqrts(), new FixedLoops(new RoslynLoop(2, 8, 9), new RoslynLoop(4, 5, 6)), hoister).Rewrite(Body);

        Assert.Equal([(2, 9), (4, 6)], hoister.Hoisted);
    }

    [Fact]
    public void WhenNothingIsMovedTheBodyIsTheSame()
    {
        Assert.Same(Body, Create(new PureSqrts(), new FixedLoops(new RoslynLoop(2, 8, 9)), new RecordingHoister()).Rewrite(Body));
    }

    [Fact]
    public void WhatTheLoopHoisterReplacedAndAddedIsSplicedIntoANewBody()
    {
        var hoister = new RecordingHoister(static (state, jump) =>
        {
            state.Replacements[jump] = [I(CilOperation.LoadInt32, 7), state.Instructions[jump]];
            state.Locals.Add(CliValueKind.F8);
            state.LocalTypes.Add(Float64);
        });

        var rewritten = Create(new PureSqrts(), new FixedLoops(new RoslynLoop(2, 8, 9)), hoister).Rewrite(Body);

        Assert.NotSame(Body, rewritten);
        Assert.Equal(Body.Instructions.Length + 1, rewritten.Instructions.Length);
        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[2].Operation);
        Assert.Equal(CilOperation.Branch, rewritten.Instructions[3].Operation);
        Assert.Equal(Body.Locals.Length + 1, rewritten.Locals.Length);
        Assert.Equal(Body.LocalSignatureTypes.Length + 1, rewritten.LocalSignatureTypes.Length);
    }

    [Fact]
    public void ABodyIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => Create(new PureSqrts(), new FixedLoops(), new RecordingHoister()).Rewrite(null!));

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var reader = new MethodBranchLayoutReader(new NonFallthroughEntryFinder());
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantCallHoister(null!, reader, new FixedLoops(), new BranchLandingCounter(), new RecordingHoister(), new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantCallHoister(new PureSqrts(), null!, new FixedLoops(), new BranchLandingCounter(), new RecordingHoister(), new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantCallHoister(new PureSqrts(), reader, null!, new BranchLandingCounter(), new RecordingHoister(), new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantCallHoister(new PureSqrts(), reader, new FixedLoops(), null!, new RecordingHoister(), new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantCallHoister(new PureSqrts(), reader, new FixedLoops(), new BranchLandingCounter(), null!, new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantCallHoister(new PureSqrts(), reader, new FixedLoops(), new BranchLandingCounter(), new RecordingHoister(), null!, true));
    }

    [Fact]
    public void TheFactoryComposesAHoisterThatMovesAPureCallOfAnInvariantValueAheadOfTheLoop()
    {
        var hoister = LoopInvariantCallHoisterFactory.Create(new OperandCalledMethods(), new PureMethods(Sqrt), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()),
            new RoslynLoopFinder(), new WrittenSlotFinder(), enabled: true);

        var rewritten = hoister.Rewrite(Body);

        var jump = rewritten.Instructions.ToList().FindIndex(static instruction => instruction.Operation == CilOperation.Branch);
        Assert.Contains(rewritten.Instructions.Take(jump), static instruction => instruction.Operation == CilOperation.Call);
        Assert.Equal(Body.Locals.Length + 1, rewritten.Locals.Length);
    }
}
