// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Analysis.EditedMethods;

public sealed class DecidedCodeAnalyzerTests
{
    private static readonly MethodInstanceModel Compares = Method(0x06000001);

    [Fact]
    public void TheBodyIsAnalyzedAsASettledOneWithoutUndecidedComparisons()
    {
        var (methods, body) = (new Methods(), EditedMethodFixtures.Analysis(Method(0x06000002)).Body.Body);

        Assert.Same(methods.Answer, new DecidedCodeAnalyzer(methods).Analyze(Compares, body));

        Assert.True(methods.Request is { IsSettled: true, ComparisonsAreDecided: true });
        Assert.Same(Compares, methods.Request.Method);
        Assert.Same(body, methods.Request.RewrittenBody);
        Assert.Throws<ArgumentNullException>("methods", () => new DecidedCodeAnalyzer(null!));
        Assert.Throws<ArgumentNullException>("method", () => new DecidedCodeAnalyzer(methods).Analyze(null!, body));
        Assert.Throws<ArgumentNullException>("body", () => new DecidedCodeAnalyzer(methods).Analyze(Compares, null!));
    }

    // Which types a method compares is no part of what it was, for its items say what the program needs for it.
    [Fact]
    public void ComparisonsAreNoPartOfTheFingerprint()
    {
        var (inner, plain) = (new Fingerprints(), EditedMethodFixtures.Analysis(Compares));
        var group = new TypeSwitchGroup(new(CliTypeIdentity.Named(new("App"), "", "Compared", false), [], []), -1, plain.Instructions, [], []);
        var fingerprinter = new DecidedContributionFingerprinter(inner);

        Assert.Equal(new(5, 5), fingerprinter.Fingerprint(plain with { TypeSwitchGroups = [group] }));
        Assert.Equal(new(5, 5), fingerprinter.Fingerprint(plain));

        Assert.All(inner.Seen, static analysis => Assert.Empty(analysis.TypeSwitchGroups));
        Assert.Same(plain, inner.Seen[1]);
        Assert.Throws<ArgumentNullException>("inner", () => new DecidedContributionFingerprinter(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => fingerprinter.Fingerprint(null!));
    }

    private sealed class Methods : IReachableMethodAnalyzer
    {
        public ReachableMethodAnalysis Answer { get; } = EditedMethodFixtures.Analysis(Compares);

        public ReachableMethodRequest? Request { get; private set; }

        public ReachableMethodAnalysis Analyze(ReachableMethodRequest request)
        {
            Request = request;
            return Answer;
        }
    }

    private sealed class Fingerprints : IMethodContributionFingerprinter
    {
        public List<ReachableMethodAnalysis> Seen { get; } = [];

        public InputFingerprint Fingerprint(ReachableMethodAnalysis analysis)
        {
            Seen.Add(analysis);
            return new(5, 5);
        }
    }
}
