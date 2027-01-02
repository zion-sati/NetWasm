// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis;

// How a compile records what its methods add to the program: together with each method, or as a set of the program's items.
public sealed class MethodItemFingerprinterTests
{
    private static readonly UnaskedDefinitions NoDefinitions = new();

    [Fact]
    public void EachItemIsHashedByItsKindAndName()
    {
        var items = new MethodItemFingerprinter(new Items(), new Hasher()).Fingerprint(MethodAnalysis());

        Assert.Equal([new(3, 1), new(3, 2), new(4, 1)], items);
    }

    [Fact]
    public void AHashTellsKindsAndNamesApart()
    {
        var hasher = new ProgramItemHasher();
        InputFingerprint[] hashes = [hasher.Hash(1, "A"), hasher.Hash(1, "B"), hasher.Hash(2, "A"), hasher.Hash(1, "")];

        Assert.Equal(hashes.Length, hashes.Distinct().Count());
        Assert.Equal(hashes[0], hasher.Hash(1, "A"));
        Assert.Throws<ArgumentNullException>("name", () => hasher.Hash(1, null!));
    }

    [Fact]
    public void AnOrdinaryBuildKeepsNoItemsAndFingerprintsThemWithTheMethod()
    {
        var fingerprints = MethodContributionComposition.CreateFingerprinter(PatchAppendPolicy.Nothing, new NoReplaceableMethods(), new CallerViewFingerprinter([]), NoDefinitions, NoDefinitions);
        var items = MethodContributionComposition.CreateItemFingerprinter(PatchAppendPolicy.Nothing, NoDefinitions, NoDefinitions);

        Assert.Empty(items.Fingerprint(WithType()));
        Assert.NotEqual(fingerprints.Fingerprint(MethodAnalysis()), fingerprints.Fingerprint(WithType()));
        Assert.NotEqual(fingerprints.Fingerprint(MethodAnalysis()), fingerprints.Fingerprint(WithString()));
    }

    // A literal is neither: such a build appends the ones it lacks.
    [Fact]
    public void ABuildThatMayAppendKeepsTheItemsApartFromTheMethod()
    {
        var fingerprints = MethodContributionComposition.CreateFingerprinter(PatchAppendPolicy.Missing, new NoReplaceableMethods(), new CallerViewFingerprinter([]), NoDefinitions, NoDefinitions);
        var items = MethodContributionComposition.CreateItemFingerprinter(PatchAppendPolicy.Missing, NoDefinitions, NoDefinitions);

        Assert.Equal(fingerprints.Fingerprint(MethodAnalysis()), fingerprints.Fingerprint(WithType()));
        Assert.Single(items.Fingerprint(WithType()).Except(items.Fingerprint(MethodAnalysis())));
        Assert.Equal(items.Fingerprint(MethodAnalysis()), items.Fingerprint(WithString()));
    }

    [Fact]
    public void RejectsWhatItNeedsAndIsNotGiven()
    {
        Assert.Throws<ArgumentNullException>("items", () => new MethodItemFingerprinter(null!, new Hasher()));
        Assert.Throws<ArgumentNullException>("hasher", () => new MethodItemFingerprinter(new Items(), null!));
        Assert.Throws<ArgumentNullException>("analysis", () => new MethodItemFingerprinter(new Items(), new Hasher()).Fingerprint(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => new NoMethodItems().Fingerprint(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => new NoContributionItems().Read(null!, (_, _) => { }));
        Assert.Throws<ArgumentNullException>("give", () => new NoContributionItems().Read(MethodAnalysis(), null!));
    }

    private static ReachableMethodAnalysis WithType() =>
        MethodAnalysis() with { Instructions = Facts() with { AllocatedTypes = [Named("X")] } };

    private static ReachableMethodAnalysis WithString() =>
        MethodAnalysis() with { Instructions = Facts() with { Strings = ["text"] } };

    private sealed class Items : IMethodContributionItemReader
    {
        public void Read(ReachableMethodAnalysis analysis, Action<int, IReadOnlyList<string>> give)
        {
            give(3, ["a", "bb"]);
            give(4, ["c"]);
        }
    }

    private sealed class Hasher : IProgramItemHasher
    {
        public InputFingerprint Hash(int kind, string name) => new((ulong)kind, (ulong)name.Length);
    }
}
