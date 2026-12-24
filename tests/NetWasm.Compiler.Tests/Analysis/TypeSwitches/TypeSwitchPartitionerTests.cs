// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class TypeSwitchPartitionerTests
{
    private static readonly CliTypeIdentity X = TypeComparisonSiteFinderTests.X;
    private static readonly CliTypeIdentity Y = CliTypeIdentity.Named(Assembly, "Fixture", "Y", false);

    [Fact]
    public void ABodyWithoutComparisonsHasNoPartition()
    {
        Assert.Null(Partitioner().Partition(Graph(Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(1, CilOperation.Return)))));
    }

    [Theory]
    [InlineData(CilOperation.BranchIfFalse)]
    [InlineData(CilOperation.BranchIfTrue)]
    public void TheEqualEdgeGuardsItsBlockAndTheTypeofIsTheGroups(CilOperation test)
    {
        // if (t == typeof(X)) return 1; return -1; with the equal block first (brfalse) or after the jump (brtrue).
        var equalFirst = test == CilOperation.BranchIfFalse;
        var partition = Partitioner().Partition(Graph(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, test, new CilOperand.BranchTarget(7)),
            Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(equalFirst ? 1 : -1)),
            Instruction(6, CilOperation.Return),
            Instruction(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(equalFirst ? -1 : 1)),
            Instruction(8, CilOperation.Return))));

        Assert.NotNull(partition);
        var group = Assert.Single(partition.Groups);
        Assert.Equal(X, group.Site.Type);
        Assert.Equal(-1, group.Parent);
        Assert.Equal(equalFirst ? [0, 1, 1, 0, 0, 1, 1, 0, 0] : [0, 1, 1, 0, 0, 0, 0, 1, 1], partition.Instructions);
    }

    [Fact]
    public void AnEqualEdgeIntoAJoinGuardsNothingButTheTypeof()
    {
        // if (t == typeof(X) || t == typeof(Y)) return 1; return -1;
        var partition = Partitioner().Partition(Graph(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(9)),
            Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(5, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Y)),
            Instruction(6, CilOperation.MaterializeType),
            Instruction(7, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(9)),
            Instruction(8, CilOperation.Branch, new CilOperand.BranchTarget(11)),
            Instruction(9, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(10, CilOperation.Return),
            Instruction(11, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)),
            Instruction(12, CilOperation.Return))));

        Assert.NotNull(partition);
        Assert.Equal([X, Y], partition.Groups.Select(group => group.Site.Type));
        Assert.All(partition.Groups, group => Assert.Equal(-1, group.Parent));
        Assert.Equal([0, 1, 1, 0, 0, 2, 2, 0, 0, 0, 0, 0, 0], partition.Instructions);
    }

    [Fact]
    public void AComparisonInsideAnotherGuardedRegionIsItsChild()
    {
        // if (t == typeof(X)) { if (u == typeof(Y)) return 2; return 1; } return -1;
        var partition = Partitioner().Partition(Graph(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(15)),
            Instruction(5, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(6, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Y)),
            Instruction(7, CilOperation.MaterializeType),
            Instruction(8, CilOperation.CompareEqual),
            Instruction(9, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(12)),
            Instruction(10, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            Instruction(11, CilOperation.Return),
            Instruction(12, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(13, CilOperation.Return),
            Instruction(14, CilOperation.Nop),
            Instruction(15, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)),
            Instruction(16, CilOperation.Return))));

        Assert.NotNull(partition);
        Assert.Equal([-1, 0], partition.Groups.Select(group => group.Parent));
        Assert.Equal([0, 1, 1, 0, 0, 1, 2, 2, 1, 1, 2, 2, 1, 1, 0, 0, 0], partition.Instructions);
    }

    [Fact]
    public void ALoopHeaderTheGuardedBlockBranchesBackToStaysOutside()
    {
        // do-while shape: the test is the loop's header, its equal edge enters the body, which falls back into the test.
        var partition = Partitioner().Partition(Graph(Body(
            Instruction(0, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(4, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(5, CilOperation.MaterializeType),
            Instruction(6, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(1)),
            Instruction(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(8, CilOperation.Return))));

        Assert.NotNull(partition);
        Assert.Equal([0, 1, 1, 0, 1, 1, 0, 0, 0], partition.Instructions);
    }

    [Fact]
    public void AHandlerIsInTheRegionItsTryStartsIn()
    {
        // if (t == typeof(X)) { try { Work(); } catch (E) { } return 1; } return -1; with an unreachable nop at 9.
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(12)),
            Instruction(5, CilOperation.Call, new CilOperand.MethodInstance(Method())),
            Instruction(6, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            Instruction(7, CilOperation.Pop),
            Instruction(8, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            Instruction(9, CilOperation.Nop),
            Instruction(10, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(11, CilOperation.Return),
            Instruction(12, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)),
            Instruction(13, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Catch, 5, 2, 7, 2, new EntityKey(Assembly, 0x02000009), null)],
        };

        var partition = Partitioner().Partition(Graph(body));

        Assert.NotNull(partition);
        Assert.Equal([0, 1, 1, 0, 0, 1, 1, 1, 1, 0, 1, 1, 0, 0], partition.Instructions);
    }

    [Fact]
    public void AHandlerOfATryOutsideEveryRegionIsInNone()
    {
        // try { Work(); if (t == typeof(X)) Work(); } catch { }: the handler runs whatever the comparison answers, since the
        // try can throw before it.
        var body = Body(
            Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(Method())),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(3, CilOperation.MaterializeType),
            Instruction(4, CilOperation.CompareEqual),
            Instruction(5, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
            Instruction(6, CilOperation.Call, new CilOperand.MethodInstance(Method())),
            Instruction(7, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            Instruction(8, CilOperation.Pop),
            Instruction(9, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            Instruction(10, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(11, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Catch, 0, 8, 8, 2, new EntityKey(Assembly, 0x02000009), null)],
        };

        var partition = Partitioner().Partition(Graph(body));

        Assert.NotNull(partition);
        Assert.Equal([0, 0, 1, 1, 0, 0, 1, 0, 0, 0, 0, 0], partition.Instructions);
    }

    [Fact]
    public void ACompareEqualWhoseAnswerIsNotTestedGuardsOnlyItsTypeof()
    {
        var partition = Partitioner().Partition(Graph(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, CilOperation.Return))));

        Assert.NotNull(partition);
        Assert.Equal([0, 1, 1, 0, 0], partition.Instructions);
    }

    // A comparison in a block the entry never reaches guards nothing: its typeof alone is its group's.
    [Fact]
    public void AComparisonInUnreachableCodeGuardsOnlyItsTypeof()
    {
        var partition = Partitioner().Partition(Graph(Body(
            Instruction(0, CilOperation.Branch, new CilOperand.BranchTarget(8)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(3, CilOperation.MaterializeType),
            Instruction(4, CilOperation.CompareEqual),
            Instruction(5, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
            Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(7, CilOperation.Return),
            Instruction(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)),
            Instruction(9, CilOperation.Return))));

        Assert.NotNull(partition);
        var group = Assert.Single(partition.Groups);
        Assert.Equal(5, group.Site.Branch);
        Assert.Equal([0, 0, 1, 1, 0, 0, 0, 0, 0, 0], partition.Instructions);
    }

    [Fact]
    public void RejectsMissingDependenciesAndGraph()
    {
        var sites = TypeComparisonSiteFinderTests.Finder();
        var dominance = new ExceptionalDominanceAnalyzer(new DominatorTreeBuilder());
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchPartitioner(null!, dominance, new TypeComparisonGuardFinder(), new TypeSwitchRegionAssigner()));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchPartitioner(sites, null!, new TypeComparisonGuardFinder(), new TypeSwitchRegionAssigner()));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchPartitioner(sites, dominance, null!, new TypeSwitchRegionAssigner()));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchPartitioner(sites, dominance, new TypeComparisonGuardFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => Partitioner().Partition(null!));
    }

    internal static TypeSwitchPartitioner Partitioner() =>
        new(TypeComparisonSiteFinderTests.Finder(), new ExceptionalDominanceAnalyzer(new DominatorTreeBuilder()),
            new TypeComparisonGuardFinder(), new TypeSwitchRegionAssigner());

    private static ControlFlowGraph Graph(CilMethodBody body) => new ControlFlowGraphBuilderFactory().Create().Build(body);
}
