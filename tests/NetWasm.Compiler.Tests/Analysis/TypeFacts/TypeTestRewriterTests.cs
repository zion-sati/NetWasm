// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

public sealed class TypeTestRewriterTests
{
    [Theory]
    [InlineData(CilOperation.IsInstance)]
    [InlineData(CilOperation.CastClass)]
    public void ATestEveryObjectPassesGoes(CilOperation operation) =>
        Assert.Equal([CilOperation.LoadArgument, CilOperation.Nop, CilOperation.Return], Operations(operation, TypeTestAnswer.Always));

    [Fact]
    public void ATestNoObjectPassesIsNull() => Assert.Equal(
        [CilOperation.LoadArgument, CilOperation.Pop, CilOperation.LoadNull, CilOperation.Return],
        Operations(CilOperation.IsInstance, TypeTestAnswer.Never));

    [Fact]
    public void ACastThatThrowsAndAnUndecidedTestStay()
    {
        var failing = Tested(CilOperation.CastClass);
        var undecided = Tested(CilOperation.IsInstance);

        Assert.Same(failing, Rewriter(TypeTestAnswer.Never).Rewrite(failing));
        Assert.Same(undecided, Rewriter(TypeTestAnswer.Unknown).Rewrite(undecided));
        Assert.Same(undecided, Rewriter(TypeTestAnswer.Always, fact: null).Rewrite(undecided));
    }

    [Fact]
    public void ABodyIsAnalyzedOnceAndOnlyForATest()
    {
        var analyzer = new Analyzes();
        var rewriter = Rewriter(TypeTestAnswer.Always, analyzer: analyzer);
        var plain = Body(Method("M", 1, 1), Argument(0, 0), Row(CilOperation.Return, 1));

        Assert.Same(plain, rewriter.Rewrite(plain));
        Assert.Equal(0, analyzer.Count);
        rewriter.Rewrite(Body(Method("M", 1, 1), Argument(0, 0), Row(CilOperation.IsInstance, 1, new CilOperand.TypeIdentity(Square)),
            Row(CilOperation.CastClass, 1, new CilOperand.TypeIdentity(Square)), Row(CilOperation.Return, 1)));
        Assert.Equal(1, analyzer.Count);
    }

    [Fact]
    public void ItsServicesAndBodyAreRequired()
    {
        var (analyzer, tests, facts, decider) = (new Analyzes(), new TypeTestReader(), new Facts(Square), new Decides(TypeTestAnswer.Always));

        Assert.Throws<ArgumentNullException>(() => new TypeTestRewriter(null!, tests, facts, decider));
        Assert.Throws<ArgumentNullException>(() => new TypeTestRewriter(analyzer, null!, facts, decider));
        Assert.Throws<ArgumentNullException>(() => new TypeTestRewriter(analyzer, tests, null!, decider));
        Assert.Throws<ArgumentNullException>(() => new TypeTestRewriter(analyzer, tests, facts, null!));
        Assert.Throws<ArgumentNullException>(() => new TypeTestRewriter(analyzer, tests, facts, decider).Rewrite(null!));
    }

    private static CilMethodBody Tested(CilOperation operation) => Body(Method("M", 1, 1),
        Argument(0, 0), Row(operation, 1, new CilOperand.TypeIdentity(Circle)), Row(CilOperation.Return, 1));

    private static IEnumerable<CilOperation> Operations(CilOperation operation, TypeTestAnswer answer) =>
        Rewriter(answer).Rewrite(Tested(operation)).Instructions.Select(static instruction => instruction.Operation);

    private static TypeTestRewriter Rewriter(TypeTestAnswer answer, Analyzes? analyzer = null) => Rewriter(answer, Square, analyzer);

    private static TypeTestRewriter Rewriter(TypeTestAnswer answer, CliTypeIdentity? fact, Analyzes? analyzer = null) =>
        new(analyzer ?? new Analyzes(), new TypeTestReader(), new Facts(fact), new Decides(answer));

    internal sealed class Analyzes : ITypeFactBodyAnalyzer
    {
        internal int Count { get; private set; }

        public TypeFactBody Analyze(CilMethodBody body)
        {
            Count++;
            var (validated, origins) = KnownArguments.KnownArgumentTestKit.Analyze(body);
            return new(body, validated, origins, ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>.Empty,
                new Dictionary<int, int>(), new Dictionary<int, CliTypeIdentity>());
        }
    }

    internal sealed class Facts(CliTypeIdentity? type, bool exact = true) : IReferenceTypeFactReader
    {
        public TypeFact? Read(TypeFactBody body, int consumer) => type is null ? null : new(type, exact);

        public TypeFact? Read(TypeFactBody body, int consumer, int depth) => throw new NotSupportedException();
    }

    private sealed class Decides(TypeTestAnswer answer) : ITypeTestDecider
    {
        public TypeTestAnswer Decide(TypeFact fact, CliTypeIdentity target) => answer;
    }
}
