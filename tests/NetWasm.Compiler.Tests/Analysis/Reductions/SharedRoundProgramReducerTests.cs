// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Reductions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Constants;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Reductions;

public sealed class SharedRoundProgramReducerTests
{
    private static readonly ImmutableDictionary<string, CilMethodBody> Nothing = ImmutableDictionary<string, CilMethodBody>.Empty;
    private static readonly ReachableProgram Program = ConstantArgumentProgramReducerTests.Program(ConstantArgumentProgramReducerTests.Managed());

    [Fact]
    public void EveryReducerReadsTheSameProgramAndTheirChangesShareTheRound()
    {
        var first = new RecordingReducer(Nothing.Add("one", Constant(1)));
        var second = new RecordingReducer(Nothing.Add("two", Constant(2)));

        var changes = Reduce(first, new RecordingReducer(Nothing), second);

        Assert.Equal(["one", "two"], changes.Keys.Order(StringComparer.Ordinal));
        Assert.Same(Program, first.Read);
        Assert.Same(Program, second.Read);
    }

    // The later change waits: the next round's program holds the first, and the later reducer reads that.
    [Fact]
    public void AMethodTwoReducersChangeTakesTheFirstChange()
    {
        var earlier = Constant(1);

        var changes = Reduce(new RecordingReducer(Nothing.Add("one", earlier)), new RecordingReducer(Nothing.Add("one", Constant(2)).Add("two", Constant(3))));

        Assert.Same(earlier, changes["one"]);
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void NoChangeEndsTheRounds() => Assert.Empty(Reduce(new RecordingReducer(Nothing)));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("reducers", () => new SharedRoundProgramReducer(default));
        Assert.Throws<ArgumentException>("reducers", () => new SharedRoundProgramReducer([null!]));
        var reducer = new SharedRoundProgramReducer([]);
        Assert.Throws<ArgumentNullException>("program", () => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>("roots", () => reducer.Reduce(Program, null!));
    }

    private static ImmutableDictionary<string, CilMethodBody> Reduce(params ImmutableArray<IReachableProgramReducer> reducers)
    {
        var shared = new SharedRoundProgramReducer(reducers);
        return shared.Reduce(Program, ReachabilityRoots.Empty);
    }

    private static CilMethodBody Constant(int value) =>
        Body(Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)), Instruction(1, CilOperation.Return));

    private sealed class RecordingReducer(ImmutableDictionary<string, CilMethodBody> result) : IReachableProgramReducer
    {
        public ReachableProgram? Read { get; private set; }

        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
        {
            Read = program;
            return result;
        }
    }
}
