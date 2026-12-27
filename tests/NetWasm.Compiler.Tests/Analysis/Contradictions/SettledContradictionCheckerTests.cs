// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Contradictions;

public sealed class SettledContradictionCheckerTests
{
    private static readonly ReachabilityRoots Roots = ReachabilityRoots.Empty with { Methods = [new(new("Values"), 1)] };

    private readonly PendingContradiction _pending = new();
    private readonly ReceiverFlowRestart _restart = new();
    private readonly Next _next = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutAContradictionTheNextCheckDecides(bool stands)
    {
        _next.Stands = stands;
        _restart.Replays = true;
        var program = ValidationTestData.Program();

        Assert.Equal(stands, Checker().Check(program, Roots));

        Assert.Equal((program, Roots), Assert.Single(_next.Asked));
        Assert.False(_restart.Requested);
    }

    [Fact]
    public void AContradictionOfReplayedReceiversAsksForNewOnes()
    {
        (_pending.Text, _restart.Replays) = ("a constant", true);

        Assert.False(Checker().Check(ValidationTestData.Program(), Roots));

        Assert.True(_restart.Requested);
        Assert.Null(_pending.Text);
        Assert.Empty(_next.Asked);
    }

    [Fact]
    public void AContradictionOfReceiversJustFollowedEndsTheAnalysis()
    {
        _pending.Text = "a constant";

        var failure = Assert.Throws<UnsettledProgramException>(() => Checker().Check(ValidationTestData.Program(), Roots));

        Assert.Equal(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, "a constant"), failure.Diagnostic);
        Assert.False(_restart.Requested);
    }

    [Fact]
    public void TheProgramAndItsRootsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("program", () => Checker().Check(null!, Roots));
        Assert.Throws<ArgumentNullException>("roots", () => Checker().Check(ValidationTestData.Program(), null!));
    }

    private SettledContradictionChecker Checker() => new(_pending, _restart, _next);

    private sealed class Next : ISettledProgramChecker
    {
        public bool Stands { get; set; }

        public List<(ReachableProgram Program, ReachabilityRoots Roots)> Asked { get; } = [];

        public bool Check(ReachableProgram program, ReachabilityRoots roots)
        {
            Asked.Add((program, roots));
            return Stands;
        }
    }
}
