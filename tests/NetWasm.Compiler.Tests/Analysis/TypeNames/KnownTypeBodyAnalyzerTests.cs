// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static Constants.ConstantRewriteTestSupport;
using static KnownTypeNameFixtures;

public sealed class KnownTypeBodyAnalyzerTests
{
    [Fact]
    public void ATypeIsFollowedThroughCopiesAndLocals()
    {
        var known = Analyzer().Analyze(WithLocals([Token(0), TypeOf(1, Known), Instruction(2, CilOperation.Duplicate), Store(3, 0), Store(4, 1),
            Load(5, 0), .. Drops(6)]))!;

        Assert.Equal([1, 2, 5], known.Types.Keys.Order());
        Assert.All(known.Types.Values, type => Assert.Equal(Known, type));
    }

    // The second type is stored on one path only, and the local holds null where neither store ran.
    [Fact]
    public void ALocalThatCanHoldAnotherValueIsNotFollowed()
    {
        var twoStores = WithLocals([Token(0), TypeOf(1, Known), Store(2, 0), Argument(3), Unless(4, 8), Token(5), TypeOf(6, Other), Store(7, 0),
            Load(8, 0), .. Drops(9)]);
        var maybeNone = WithLocals([Argument(0), Unless(1, 5), Token(2), TypeOf(3, Known), Store(4, 0), Load(5, 0), .. Drops(6)]);

        Assert.Equal([1, 6], Analyzer().Analyze(twoStores)!.Types.Keys.Order());
        Assert.Equal([3], Analyzer().Analyze(maybeNone)!.Types.Keys);
    }

    [Fact]
    public void ACopyOfAnotherValueHasNoType()
    {
        var body = WithLocals([Token(0), TypeOf(1, Known), Instruction(2, CilOperation.Pop), Argument(3), Instruction(4, CilOperation.Duplicate),
            Instruction(5, CilOperation.Pop), Store(6, 0), Load(7, 0), .. Drops(8)]);

        Assert.Equal([1], Analyzer().Analyze(body)!.Types.Keys);
    }

    // The analysis has no stack in code nothing reaches, and none of the locals where the method is too large to follow.
    [Fact]
    public void WhatTheAnalysisCannotFollowHasNoType()
    {
        var unreached = Body([.. Returns(0), Token(2), TypeOf(3, Known), Instruction(4, CilOperation.Duplicate), Instruction(5, CilOperation.Pop), .. Drops(6)]);
        var held = WithLocals([Token(0), TypeOf(1, Known), Store(2, 0), Load(3, 0), .. Drops(4)]);
        var large = new KnownTypeBodyAnalyzer(new KnownTypeObjectReader(), new ControlFlowGraphBuilderFactory().Create(), Stacks(), Origins(), new TooLarge());

        Assert.Equal([3], Analyzer().Analyze(unreached)!.Types.Keys);
        Assert.Equal([1], large.Analyze(held)!.Types.Keys);
    }

    [Fact]
    public void AMethodThatNamesNoTypeIsNotAnalyzed() =>
        Assert.Null(Analyzer(new NoGraphs()).Analyze(Body([Argument(0), .. Drops(1)])));

    [Fact]
    public void ItsServicesAndTheMethodAreRequired()
    {
        var (types, graphs, stacks, origins, locals) =
            (new KnownTypeObjectReader(), new ControlFlowGraphBuilderFactory().Create(), Stacks(), Origins(), new TooLarge());

        Assert.Throws<ArgumentNullException>(() => new KnownTypeBodyAnalyzer(null!, graphs, stacks, origins, locals));
        Assert.Throws<ArgumentNullException>(() => new KnownTypeBodyAnalyzer(types, null!, stacks, origins, locals));
        Assert.Throws<ArgumentNullException>(() => new KnownTypeBodyAnalyzer(types, graphs, null!, origins, locals));
        Assert.Throws<ArgumentNullException>(() => new KnownTypeBodyAnalyzer(types, graphs, stacks, null!, locals));
        Assert.Throws<ArgumentNullException>(() => new KnownTypeBodyAnalyzer(types, graphs, stacks, origins, null!));
        Assert.Throws<ArgumentNullException>(() => Analyzer().Analyze(null!));
    }

    private static CilMethodBody WithLocals(CilInstruction[] instructions) =>
        Body(instructions) with { Locals = [CliValueKind.ManagedReference, CliValueKind.ManagedReference] };

    private static CilInstruction Argument(int offset) => Instruction(offset, CilOperation.LoadArgument, new CilOperand.Index(0));

    private static CilInstruction Store(int offset, int local) => Instruction(offset, CilOperation.StoreLocal, new CilOperand.Index(local));

    private static CilInstruction Load(int offset, int local) => Instruction(offset, CilOperation.LoadLocal, new CilOperand.Index(local));

    private static CilInstruction Unless(int offset, int target) =>
        Instruction(offset, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(target));

    private sealed class TooLarge : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots) => null;
    }
}
