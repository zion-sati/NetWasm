// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// A closed comparison's instructions are answered false in place, and the branch that tests it decides, over a fake decider.
public sealed class TypeComparisonRewriterTests
{
    private static readonly CliTypeIdentity X = Named("X");

    private readonly Branches _branches = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new TypeComparisonRewriter(null!));
        var managed = Managed();

        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!, []));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(managed, null!));
    }

    [Fact]
    public void EachClosedComparisonsInstructionsAreReplacedAtTheirIndexes()
    {
        var managed = Managed();
        var site = new TypeComparisonSite(X, [1, 3], [Instruction(1, CilOperation.Pop), Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(7))]);

        var rewritten = Rewriter().Rewrite(managed, [Closed(site)]);

        Assert.Equal(
            [CilOperation.LoadInt32, CilOperation.Pop, CilOperation.LoadInt32, CilOperation.LoadInt32, CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(7), rewritten.Instructions[3].Operand);
        Assert.Equal(managed.Body.Instructions[0], rewritten.Instructions[0]);
        Assert.Equal(managed.Body.Instructions[2], rewritten.Instructions[2]);
        Assert.Equal(5, managed.Body.Instructions.Length);
        Assert.Equal(CilOperation.LoadInt32, managed.Body.Instructions[1].Operation);
    }

    [Fact]
    public void TheBranchTestingEachComparisonDecidesAfterItsInstructionsAreReplaced()
    {
        var site = new TypeComparisonSite(X, [1], [Instruction(1, CilOperation.Pop)]);
        var other = new TypeComparisonSite(X, [2], [Instruction(2, CilOperation.Pop)]);

        Rewriter().Rewrite(Managed(), [Closed(site), Closed(other)]);

        Assert.Equal([site, other], _branches.Sites);
        Assert.Equal([CilOperation.Pop, CilOperation.Pop], _branches.Replaced);
    }

    [Fact]
    public void AnInstructionTwoComparisonsRewriteFails()
    {
        var site = new TypeComparisonSite(X, [1], [Instruction(1, CilOperation.Pop)]);
        var managed = Managed();

        var failure = Assert.Throws<InvalidOperationException>(() => Rewriter().Rewrite(managed, [Closed(site), Closed(site)]));

        Assert.Contains($"Two comparisons with typeof in {managed.Method.CanonicalName} rewrite instruction 1", failure.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void NoClosedComparisonLeavesTheInstructionsAsTheyWere()
    {
        var managed = Managed();

        var rewritten = Rewriter().Rewrite(managed, []);

        Assert.Equal(managed.Body.Instructions, rewritten.Instructions);
        Assert.Empty(_branches.Sites);
    }

    private TypeComparisonRewriter Rewriter() => new(_branches);

    private static TypeSwitchGroup Closed(TypeComparisonSite site) => new(site, -1, Facts(), [], []);

    private static ManagedMethodBody Managed() => TypeSwitchFoldTestSupport.Managed(Method("Fixture.Owner", "Resolve1", 1), Body(
        Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
        Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
        Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(4)),
        Instruction(4, CilOperation.Return)));

    private sealed class Branches : ITypeComparisonBranchDecider
    {
        public List<TypeComparisonSite> Sites { get; } = [];

        public List<CilOperation> Replaced { get; } = [];

        public void Decide(ImmutableArray<CilInstruction>.Builder instructions, TypeComparisonSite site)
        {
            Sites.Add(site);
            Replaced.Add(instructions[site.Indexes[0]].Operation);
        }
    }
}
