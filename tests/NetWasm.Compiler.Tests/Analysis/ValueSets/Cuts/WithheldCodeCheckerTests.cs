// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets.Cuts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Cuts;

public sealed class WithheldCodeCheckerTests
{
    private static readonly ReachabilityRoots Roots = ReachabilityRoots.Empty with { Methods = [new(new("Values"), 1)] };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AProgramWithNoStopReachedStands(bool replays)
    {
        var (finder, steps, restart) = (new Finder(null), new RecordingAnalysisSteps(), new ReceiverFlowRestart { Replays = replays });
        var program = ValidationTestData.Program();

        Assert.True(new WithheldCodeChecker(finder, restart, steps).Check(program, Roots));

        Assert.Equal((program, Roots), Assert.Single(finder.Asked));
        Assert.False(restart.Requested);
        Assert.Equal(["left out code check"], steps.Steps);
    }

    // Replayed receivers can only show more than there are: the program is built again with receivers followed anew.
    [Fact]
    public void AStopReachedWithReplayedReceiversAsksForNewOnes()
    {
        var restart = new ReceiverFlowRestart { Replays = true };
        Assert.False(Checker(restart).Check(ValidationTestData.Program(), Roots));
        Assert.True(restart.Requested);
    }

    [Fact]
    public void AStopReachedWithReceiversJustFollowedFailsTheCompile()
    {
        var restart = new ReceiverFlowRestart();
        var failure = Assert.Throws<CompilerException>(() => Checker(restart).Check(ValidationTestData.Program(), Roots));
        Assert.Equal(DiagnosticCode.CompilerInvariant, failure.Diagnostic.Code);
        // It names the method, asks for a report and tells how to build the program meanwhile.
        Assert.Contains($"{Take.CanonicalName} at 0003", failure.Message, StringComparison.Ordinal);
        Assert.Contains("please report it", failure.Message, StringComparison.Ordinal);
        Assert.Contains("NetWasmManagedUntakenBranchElimination to Disabled", failure.Message, StringComparison.Ordinal);
        Assert.False(restart.Requested);
    }

    [Fact]
    public void TheProgramAndItsRootsAreRequired()
    {
        var checker = Checker(new());
        Assert.Throws<ArgumentNullException>("program", () => checker.Check(null!, Roots));
        Assert.Throws<ArgumentNullException>("roots", () => checker.Check(ValidationTestData.Program(), null!));
    }

    private static WithheldCodeChecker Checker(ReceiverFlowRestart restart) =>
        new(new Finder(new(Take, new(3, 4, CilOperation.Throw, new CilOperand.NeverRuns { RuledOut = true }))), restart, UnrecordedAnalysisSteps.Instance);

    private sealed class Finder(ReachedStop? stop) : IReachedStopFinder
    {
        public List<(ReachableProgram Program, ReachabilityRoots Roots)> Asked { get; } = [];

        public ReachedStop? Find(ReachableProgram program, ReachabilityRoots roots)
        {
            Asked.Add((program, roots));
            return stop;
        }
    }
}
