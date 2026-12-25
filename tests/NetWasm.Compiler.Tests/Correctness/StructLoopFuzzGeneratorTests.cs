// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class StructLoopFuzzGeneratorTests
{
    private readonly StructLoopFuzzGenerator _subject = new(new StructLoopMethodWriter(new StructLoopBodyWriter()));

    [Fact]
    public void ASeedAlwaysGivesTheSameProgram()
    {
        var first = _subject.Generate(7);

        Assert.Equal(first.Fixture.Source, _subject.Generate(7).Fixture.Source);
        Assert.NotEqual(first.Fixture.Source, _subject.Generate(8).Fixture.Source);
        Assert.Equal(("StructLoopFuzz00000007", 7), (first.Name, first.Seed));
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7], first.Fixture.Inputs);
    }

    [Fact]
    public void EveryMethodIsRunByOneInput()
    {
        var tree = CSharpSyntaxTree.ParseText(_subject.Generate(7).Fixture.Source, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(tree.GetDiagnostics(TestContext.Current.CancellationToken));
        var run = tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<SwitchSectionSyntax>()
            .SelectMany(section => section.DescendantNodes().OfType<InvocationExpressionSyntax>())
            .Select(call => call.Expression.ToString()).Where(static called => called[0] == 'M').Order();
        Assert.Equal(Enumerable.Range(0, 64).Select(index => "M" + index).Order(), run);
    }

    [Fact]
    public void ItNeedsAMethodWriter() =>
        Assert.Throws<ArgumentNullException>("methods", () => new StructLoopFuzzGenerator(null!));
}
