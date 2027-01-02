// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Contradictions;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// A body a reduction rewrote after a build folded it keeps that build's fold, and a later build that can make its type contradicts it.
public sealed class KeptFoldVerifierTests
{
    private readonly RecordingContradictions _contradictions = new();
    private readonly ContradictedFolds _folds = new();
    private static readonly CliTypeIdentity X = Named("X");
    private static readonly CliTypeIdentity Y = Named("Y");

    private static readonly IReadOnlyDictionary<string, ImmutableArray<CliTypeIdentity>> NoFolds =
        new Dictionary<string, ImmutableArray<CliTypeIdentity>>();

    [Fact]
    public void RejectsMissingArguments()
    {
        var verifier = new KeptFoldVerifier(_contradictions, _folds);

        Assert.Throws<ArgumentNullException>("contradictions", () => new KeptFoldVerifier(null!, _folds));
        Assert.Throws<ArgumentNullException>("folds", () => new KeptFoldVerifier(_contradictions, null!));
        Assert.Throws<ArgumentNullException>(() => verifier.Verify(null!, null, NoFolds));
        Assert.Throws<ArgumentNullException>(() => verifier.Verify(Made(X), null, null!));
    }

    [Fact]
    public void ABodyRewrittenAfterItsFoldKeepsTheFoldAndSaysSoOnceTheTypeCanBeMade()
    {
        var verifier = new KeptFoldVerifier(_contradictions, _folds);
        var rewritten = Rewritten("Fixture.Owner::M");
        var folds = Folds("Fixture.Owner::M", X);

        verifier.Verify(Made(Y), rewritten, folds);
        Assert.Empty(_contradictions.Found);
        Assert.Empty(_folds.Types);
        verifier.Verify(Made(X), rewritten, NoFolds);

        Assert.Equal([X], _folds.Types);

        Assert.Contains("A reduction rewrote Fixture.Owner::M after a comparison in it with typeof(" + X.CanonicalName + ") was folded",
            Assert.Single(_contradictions.Found), StringComparison.Ordinal);
    }

    // The build folded the rewritten body itself, so the next build, given the same body, decides it again.
    [Fact]
    public void ABodyTheLastBuildAnalyzedAsItIsKeepsNothing()
    {
        var verifier = new KeptFoldVerifier(_contradictions, _folds);
        var rewritten = Rewritten("Fixture.Owner::M");

        verifier.Verify(Made(Y), rewritten, NoFolds);
        verifier.Verify(Made(X), rewritten, Folds("Fixture.Owner::M", X));

        Assert.Empty(_contradictions.Found);
    }

    [Fact]
    public void ABodyRewrittenAgainSinceTheLastBuildKeepsItsFold()
    {
        var verifier = new KeptFoldVerifier(_contradictions, _folds);
        verifier.Verify(Made(Y), Rewritten("Fixture.Owner::M"), NoFolds);

        verifier.Verify(Made(Y), Rewritten("Fixture.Owner::M"), Folds("Fixture.Owner::M", X));

        verifier.Verify(Made(X), null, NoFolds);

        Assert.Single(_contradictions.Found);
    }

    [Fact]
    public void AMethodThatFoldedNothingKeepsNothing()
    {
        var verifier = new KeptFoldVerifier(_contradictions, _folds);

        verifier.Verify(Made(X), Rewritten("Fixture.Owner::M"), Folds("Fixture.Owner::Other", X));
        verifier.Verify(Made(X), Rewritten("Fixture.Owner::M"), NoFolds);

        Assert.Empty(_contradictions.Found);
    }

    [Fact]
    public void NoRewrittenBodiesKeepNothing()
    {
        var verifier = new KeptFoldVerifier(_contradictions, _folds);

        verifier.Verify(Made(X), null, Folds("Fixture.Owner::M", X));

        Assert.Empty(_contradictions.Found);
    }

    private static ImmutableDictionary<string, CilMethodBody> Rewritten(params string[] methods) =>
        methods.ToImmutableDictionary(method => method, _ => Body(Instruction(0, CilOperation.Return)) with { });

    private static Dictionary<string, ImmutableArray<CliTypeIdentity>> Folds(string method, CliTypeIdentity type) =>
        new Dictionary<string, ImmutableArray<CliTypeIdentity>> { [method] = [type] };
}
