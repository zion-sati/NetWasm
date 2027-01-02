// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class ProtectedRegionFuzzGeneratorTests
{
    private readonly ProtectedRegionFuzzGenerator _subject = new(new ProtectedRegionMethodWriter());

    [Fact]
    public void ASeedAlwaysGivesTheSameProgram()
    {
        var first = _subject.Generate(7);

        Assert.Equal(first.Fixture.Source, _subject.Generate(7).Fixture.Source);
        Assert.NotEqual(first.Fixture.Source, _subject.Generate(8).Fixture.Source);
        Assert.Equal(("ProtectedRegionFuzz00000007", 7), (first.Name, first.Seed));
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7], first.Fixture.Inputs);
    }

    [Fact]
    public void EveryMethodIsRunByOneInput()
    {
        var root = Parse(_subject.Generate(7));

        var written = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Select(method => method.Identifier.Text)
            .Where(name => name.Length > 1 && name[0] == 'M').Order().ToArray();
        var run = root.DescendantNodes().OfType<SwitchSectionSyntax>().SelectMany(section => section.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()).Select(call => call.ArgumentList.Arguments[1].ToString()).Order();
        Assert.Equal(40, written.Length);
        Assert.Equal(written, run);
    }

    // A few seeds together use every form, or the programs would test less than they say.
    [Fact]
    public void TheMethodsUseEveryWayOutOfAProtectedBlock()
    {
        var kinds = Enumerable.Range(1, 6).SelectMany(seed => Parse(_subject.Generate(seed)).DescendantNodes()
                .OfType<TryStatementSyntax>().SelectMany(block => block.DescendantNodes()))
            .Select(node => node.Kind()).ToHashSet();

        HashSet<SyntaxKind> forms =
        [
            SyntaxKind.TryStatement, SyntaxKind.CatchFilterClause, SyntaxKind.FinallyClause, SyntaxKind.BreakStatement,
            SyntaxKind.ContinueStatement, SyntaxKind.GotoStatement, SyntaxKind.ReturnStatement, SyntaxKind.ThrowStatement,
            SyntaxKind.WhileStatement, SyntaxKind.DoStatement, SyntaxKind.ForStatement, SyntaxKind.IfStatement,
        ];
        Assert.Subset(kinds, forms);
    }

    private static SyntaxNode Parse(GeneratedCorpusCase program)
    {
        var tree = CSharpSyntaxTree.ParseText(program.Fixture.Source);
        Assert.Empty(tree.GetDiagnostics());
        return tree.GetRoot();
    }
}
