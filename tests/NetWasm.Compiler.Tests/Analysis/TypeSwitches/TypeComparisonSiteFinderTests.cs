// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class TypeComparisonSiteFinderTests
{
    internal static readonly CliTypeIdentity X = CliTypeIdentity.Named(Assembly, "Fixture", "X", false);

    [Fact]
    public void FindsTypeofPushedLastAndAnswersFalse()
    {
        var site = Assert.Single(Finder().Find(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.Nop),
            Instruction(3, CilOperation.MaterializeType, new CilOperand.TypeIdentity(X)),
            Instruction(4, CilOperation.CompareEqual),
            Instruction(5, CilOperation.Return))));

        Assert.Equal(X, site.Type);
        Assert.Equal([1, 3, 4], site.Indexes);
        Assert.Equal([CilOperation.Pop, CilOperation.Nop, CilOperation.LoadInt32], site.Unequal.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(0), site.Unequal[2].Operand);
        Assert.Equal([1, 3, 4], site.Unequal.Select(instruction => instruction.Offset));
    }

    [Fact]
    public void AnswersTheNegatedComparisonTrue()
    {
        var site = Assert.Single(Finder().Find(Body(
            Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(3)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(5, CilOperation.CompareEqual),
            Instruction(6, CilOperation.Return))));

        Assert.Equal([1, 2, 3, 4, 5], site.Indexes);
        Assert.Equal(
            [CilOperation.Pop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.LoadInt32],
            site.Unequal.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(1), site.Unequal[4].Operand);
    }

    [Fact]
    public void ACompareEqualNotFollowedByItsNegationAnswersFalse()
    {
        var site = Assert.Single(Finder().Find(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(5, CilOperation.Add),
            Instruction(6, CilOperation.Return))));

        Assert.Equal([1, 2, 3], site.Indexes);
        Assert.Equal(new CilOperand.ConstantI4(0), site.Unequal[2].Operand);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfEqual, CilOperation.Nop)]
    [InlineData(CilOperation.BranchIfNotEqual, CilOperation.Branch)]
    public void AnswersReferenceBranchesFalse(CilOperation branch, CilOperation answered)
    {
        var site = Assert.Single(Finder().Find(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, branch, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.Nop),
            Instruction(5, CilOperation.Return))));

        Assert.Equal(answered, site.Unequal[2].Operation);
        Assert.Equal(answered == CilOperation.Branch ? new CilOperand.BranchTarget(5) : new CilOperand.None(), site.Unequal[2].Operand);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void AnswersPureComparisonCalls(bool notEqual, int answer)
    {
        var site = Assert.Single(Finder(notEqual ? ReferenceComparison.NotEqual : ReferenceComparison.Equal).Find(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.Call, new CilOperand.MethodInstance(Method())),
            Instruction(4, CilOperation.Return))));

        Assert.Equal(new CilOperand.ConstantI4(answer), site.Unequal[2].Operand);
    }

    [Fact]
    public void FindsTypeofPushedFirstBeforeALocalRead()
    {
        var site = Assert.Single(Finder().Find(Body(
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(1, CilOperation.MaterializeType),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(2)),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, CilOperation.Return))));

        Assert.Equal([0, 1, 2, 3], site.Indexes);
        Assert.Equal(
            [CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.LoadInt32],
            site.Unequal.Select(instruction => instruction.Operation));
    }

    [Fact]
    public void ATypeofAsAnyOtherOperandIsNoSite()
    {
        var other = Method(2);
        Assert.Empty(Finder(null).Find(Body(
            // A call nothing classifies as a pure comparison.
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.Call, new CilOperand.MethodInstance(other)),
            // An unresolved call.
            Instruction(4, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(5, CilOperation.MaterializeType),
            Instruction(6, CilOperation.Call, new CilOperand.None()),
            // Pushed first, then an operand that is not a local or an argument.
            Instruction(7, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(8, CilOperation.MaterializeType),
            Instruction(9, CilOperation.LoadNull),
            Instruction(10, CilOperation.CompareEqual),
            // Pushed first and read, then no comparison.
            Instruction(11, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(12, CilOperation.MaterializeType),
            Instruction(13, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(14, CilOperation.StoreField, new CilOperand.None()),
            // A materialization of a value that is not a token.
            Instruction(15, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(16, CilOperation.MaterializeType),
            Instruction(17, CilOperation.CompareEqual),
            // Pushed first and read last.
            Instruction(18, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(19, CilOperation.MaterializeType),
            Instruction(20, CilOperation.LoadArgument, new CilOperand.Index(0)))));
    }

    [Fact]
    public void ATypeofEndingTheBodyIsNoSite()
    {
        Assert.Empty(Finder().Find(Body(
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(1, CilOperation.MaterializeType))));
        Assert.Empty(Finder().Find(Body(
            Instruction(0, CilOperation.MaterializeType),
            Instruction(1, CilOperation.Return))));
    }

    [Fact]
    public void OnlyClassesStructsNativeIntegersAndInstantiationsAreCandidates()
    {
        var definition = CliTypeIdentity.Named(Assembly, "Fixture", "List`1", false);
        var instantiation = CliTypeIdentity.GenericInstantiation(definition, [X]);
        CliTypeIdentity[] others =
        [
            definition,
            CliTypeIdentity.SzArray(X),
            CliTypeIdentity.FromStackKind(CliValueKind.I4),
            CliTypeIdentity.FromStackKind(CliValueKind.I8),
            CliTypeIdentity.UnmanagedPointer(X),
            CliTypeIdentity.GenericParameter(false, 0),
            CliTypeIdentity.GenericInstantiation(definition, [CliTypeIdentity.GenericParameter(false, 0)]),
        ];

        CliTypeIdentity[] candidates = [instantiation, CliTypeIdentity.FromStackKind(CliValueKind.NativeInt), CliTypeIdentity.Primitive("nativeuint", CliValueKind.NativeInt)];

        Assert.All(candidates, type => Assert.Equal(type, Assert.Single(Finder().Find(Comparison(type))).Type));
        Assert.All(others, type => Assert.Empty(Finder().Find(Comparison(type))));
    }

    // The next instruction that does something tests the answer, unless control can arrive between the two: then
    // nothing guards on it.
    [Theory]
    [InlineData(null, 5)]
    [InlineData(4, -1)]
    [InlineData(5, -1)]
    public void ATestedAnswerNamesItsBranchUnlessControlArrivesBeforeIt(int? entry, int branch)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, CilOperation.Nop),
            Instruction(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(8)),
            Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)),
            Instruction(7, CilOperation.Return),
            Instruction(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(9, CilOperation.Return));
        if (entry is { } target)
        {
            body = body with
            {
                Instructions = body.Instructions.Add(Instruction(10, CilOperation.Branch, new CilOperand.BranchTarget(target))),
            };
        }

        var site = Assert.Single(Finder().Find(body));

        Assert.Equal(branch, site.Branch);
        Assert.Equal(entry is null, site.TakenWhenEqual);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void AComparisonControlCanEnterPartWayIsNoSite(int target)
    {
        var body = Comparison(X);
        body = body with
        {
            Instructions = body.Instructions.Add(Instruction(4, CilOperation.Branch, new CilOperand.BranchTarget(target))),
        };

        Assert.Empty(Finder().Find(body));
    }

    [Fact]
    public void ATypeofPushedFirstThatControlCanEnterPartWayIsNoSite()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(1, CilOperation.MaterializeType),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(2)),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, CilOperation.Branch, new CilOperand.BranchTarget(2)));

        Assert.Empty(Finder().Find(body));
    }

    [Fact]
    public void AComparisonControlEntersAtItsFirstInstructionIsASite()
    {
        var body = Comparison(X);
        body = body with
        {
            Instructions = body.Instructions.Add(Instruction(4, CilOperation.Branch, new CilOperand.BranchTarget(1))),
        };

        Assert.Single(Finder().Find(body));
    }

    [Theory]
    [InlineData(2, 9, 10, 1, null)]
    [InlineData(0, 2, 10, 1, null)]
    [InlineData(0, 1, 3, 1, null)]
    [InlineData(0, 1, 1, 2, null)]
    [InlineData(0, 1, 9, 1, 2)]
    public void AComparisonAcrossAnExceptionRegionBoundaryIsNoSite(int tryOffset, int tryEnd, int handler, int handlerLength,
        int? filter)
    {
        var body = Comparison(X) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(filter is null ? CilExceptionRegionKind.Finally : CilExceptionRegionKind.Filter,
                    tryOffset, tryEnd - tryOffset, handler, handlerLength, null, filter),
            ],
        };

        Assert.Empty(Finder().Find(body));
    }

    [Fact]
    public void RejectsMissingDependenciesAndBody()
    {
        Assert.Throws<ArgumentNullException>(() => new TypeComparisonSiteFinder(null!, new Comparison(null), new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new TypeComparisonSiteFinder(new MethodFacts(), null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new TypeComparisonSiteFinder(new MethodFacts(), new Comparison(null), null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    internal static TypeComparisonSiteFinder Finder(ReferenceComparison? kind = ReferenceComparison.Equal) =>
        new(new MethodFacts(), new Comparison(kind), new NonFallthroughEntryFinder());

    // ldarg.0; ldtoken type; MaterializeType; ceq; ret
    internal static CilMethodBody Comparison(CliTypeIdentity type) => Body(
        Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type)),
        Instruction(2, CilOperation.MaterializeType),
        Instruction(3, CilOperation.CompareEqual));
}
