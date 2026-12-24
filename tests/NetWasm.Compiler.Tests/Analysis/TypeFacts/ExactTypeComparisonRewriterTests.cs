// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

public sealed class ExactTypeComparisonRewriterTests
{
    [Fact]
    public void AnExactObjectsTypeIsNamedAndItsComparisonFolded()
    {
        var folder = new Folds();
        var rewritten = Rewriter(Square, exact: true, folder).Rewrite(Call(new CilOperand.None()));

        Assert.Equal(new CilOperand.ExactType(Square), rewritten.Instructions[1].Operand);
        Assert.Equal([(1, Square)], folder.Calls);
    }

    [Fact]
    public void ATypeNamedBeforeIsComparedToo()
    {
        var folder = new Folds();
        Rewriter(null, exact: true, folder).Rewrite(Call(new CilOperand.ExactType(Circle)));

        Assert.Equal([(1, Circle)], folder.Calls);
    }

    [Fact]
    public void AnObjectOfAnUnknownClassOrAValueKeepsItsCall()
    {
        var body = Call(new CilOperand.None());

        Assert.Same(body, Rewriter(null, exact: true, new Folds()).Rewrite(body));
        Assert.Same(body, Rewriter(Square, exact: false, new Folds()).Rewrite(body));
        Assert.Same(body, Rewriter(Point, exact: true, new Folds()).Rewrite(body));
    }

    [Fact]
    public void ItsServicesAndBodyAreRequired()
    {
        var (analyzer, facts, folder, targets) = (new TypeTestRewriterTests.Analyzes(), new TypeTestRewriterTests.Facts(Square), new Folds(), new BranchTargetFinder());

        Assert.Throws<ArgumentNullException>(() => new ExactTypeComparisonRewriter(null!, facts, folder, targets));
        Assert.Throws<ArgumentNullException>(() => new ExactTypeComparisonRewriter(analyzer, null!, folder, targets));
        Assert.Throws<ArgumentNullException>(() => new ExactTypeComparisonRewriter(analyzer, facts, null!, targets));
        Assert.Throws<ArgumentNullException>(() => new ExactTypeComparisonRewriter(analyzer, facts, folder, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter(Square, exact: true, folder).Rewrite(null!));
    }

    private static CilMethodBody Call(CilOperand operand) => Body(Method("M", 1, 1),
        Argument(0, 0), Row(CilOperation.GetObjectType, 1, operand), Row(CilOperation.Return, 1));

    private static ExactTypeComparisonRewriter Rewriter(CliTypeIdentity? type, bool exact, Folds folder) =>
        new(new TypeTestRewriterTests.Analyzes(), new TypeTestRewriterTests.Facts(type, exact), folder, new BranchTargetFinder());

    private sealed class Folds : ITypeComparisonFolder
    {
        internal List<(int Index, CliTypeIdentity Exact)> Calls { get; } = [];

        public void Fold(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilInstruction>.Builder rewritten,
            int index, CliTypeIdentity exact, IReadOnlySet<int> targets) => Calls.Add((index, exact));
    }
}
