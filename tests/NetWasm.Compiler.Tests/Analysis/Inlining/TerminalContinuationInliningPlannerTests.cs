// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

using static TerminalContinuationShapes;

public sealed class TerminalContinuationInliningPlannerTests
{
    // The planner composed of its real actors.
    [Fact]
    public void SelectsUntargetedStraightLineTerminalSuffix()
    {
        var (request, suffix) = Request();

        var result = Planner().Plan(request);

        Assert.NotNull(result);
        Assert.Equal(suffix.ToArray(), result.Suffix.ToArray());
        Assert.Equal(request.CallerBody.Instructions.Length - 1, result.ConsumedThroughIndex);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsAConditionalEntryOnlyWhenItTargetsTheTerminalSuffix(bool targetsSuffix)
    {
        var (request, _) = Request();
        var instructions = ImmutableArray.Create(
            new CilInstruction(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new CilInstruction(1, 2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(targetsSuffix ? 4 : 2)),
            new CilInstruction(2, 3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            request.CallerBody.Instructions[1] with { Offset = 3, NextOffset = 4 },
            new CilInstruction(4, 5, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new CilInstruction(5, 6, CilOperation.Return, new CilOperand.None()));
        request = request with
        {
            CallerBody = request.CallerBody with { Instructions = instructions },
            CallIndex = 3,
            InstructionEntryStacks = new Dictionary<int, ImmutableArray<CliValueKind>>
            { [3] = [CliValueKind.I4], [5] = [CliValueKind.I4] },
        };

        var result = Planner().Plan(request);

        if (targetsSuffix) Assert.Null(result);
        else
        {
            Assert.NotNull(result);
            Assert.Equal(instructions[4..].ToArray(), result.Suffix.ToArray());
            Assert.Equal(5, result.ConsumedThroughIndex);
        }
    }

    [Fact]
    public void AskedInOrderEachActorSeesTheRequestAndTheSuffixIsHandedOn()
    {
        var (request, suffix) = Request();
        var log = new List<string>();
        var planner = new TerminalContinuationInliningPlanner(
            new CallSites(log, true), new Suffixes(log, suffix), new Branches(log, false));

        var result = planner.Plan(request);

        Assert.Equal(["call site", "suffix", "branch"], log);
        Assert.Equal(suffix.ToArray(), result!.Suffix.ToArray());
        Assert.Equal(request.CallerBody.Instructions.Length - 1, result.ConsumedThroughIndex);
    }

    [Theory]
    [InlineData(0, "call site")]
    [InlineData(1, "call site,suffix")]
    [InlineData(2, "call site,suffix,branch")]
    public void StopsAtTheFirstActorThatRejects(int rejecting, string expectedLog)
    {
        var (request, suffix) = Request();
        var log = new List<string>();
        var planner = new TerminalContinuationInliningPlanner(
            new CallSites(log, rejecting != 0),
            new Suffixes(log, rejecting == 1 ? null : suffix),
            new Branches(log, rejecting == 2));

        Assert.Null(planner.Plan(request));
        Assert.Equal(expectedLog, string.Join(',', log));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        var log = new List<string>();
        var (_, suffix) = Request();

        Assert.Throws<ArgumentNullException>(() => new TerminalContinuationInliningPlanner(
            null!, new Suffixes(log, suffix), new Branches(log, false)));
        Assert.Throws<ArgumentNullException>(() => new TerminalContinuationInliningPlanner(
            new CallSites(log, true), null!, new Branches(log, false)));
        Assert.Throws<ArgumentNullException>(() => new TerminalContinuationInliningPlanner(
            new CallSites(log, true), new Suffixes(log, suffix), null!));
    }

    [Fact]
    public void RejectsInvalidInputs()
    {
        var planner = Planner();
        var (request, _) = Request();

        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(request with { CallerBody = null! }));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(request with { Inlining = null! }));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(request with { InstructionEntryStacks = null! }));
        Assert.Throws<ArgumentOutOfRangeException>(() => planner.Plan(request with { CallIndex = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => planner.Plan(
            request with { CallIndex = request.CallerBody.Instructions.Length }));
    }

    private sealed class CallSites(List<string> log, bool answer) : ITerminalCallSiteChecker
    {
        public bool IsTerminalCall(TerminalContinuationInliningRequest request)
        {
            log.Add("call site");
            return answer;
        }
    }

    private sealed class Suffixes(List<string> log, ImmutableArray<CilInstruction>? answer) : ITerminalSuffixReader
    {
        public ImmutableArray<CilInstruction>? Read(TerminalContinuationInliningRequest request)
        {
            log.Add("suffix");
            return answer;
        }
    }

    private sealed class Branches(List<string> log, bool answer) : ISuffixBranchChecker
    {
        public bool IsBranchedInto(CilMethodBody body, ImmutableArray<CilInstruction> suffix)
        {
            log.Add("branch");
            return answer;
        }
    }
}
