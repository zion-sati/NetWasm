// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// What keeps an edited method from adding to the program what it added in the last compile.
public sealed class ContributionObstacleFinderTests
{
    private static readonly MethodInstanceModel Method = EditedMethodFixtures.Method(0x06000001);
    private static readonly ReachableMethodAnalysis Analysis = EditedMethodFixtures.Analysis(Method) with { Contribution = new(5, 5) };

    [Fact]
    public void AMethodThatAddsWhatItAddedIsNoObstacle() =>
        Assert.Null(Find(EditedMethodFixtures.Edited(Analysis), MethodFlowContributionRecorder.Combine(new(5, 5), new(7, 7))));

    [Fact]
    public void AMethodThatGivesTheFlowAnotherContributionIsNamed() =>
        Assert.Equal($"{Method.CanonicalName} changed what it adds to the program",
            Find(EditedMethodFixtures.Edited(Analysis), MethodFlowContributionRecorder.Combine(new(5, 5), new(8, 8))));

    [Fact]
    public void AMethodWithoutAnInstanceOfItsOwnIsNamedFirst() =>
        Assert.Equal($"{Method.Definition.Key} has no instance of its own to analyze alone",
            Find(EditedMethodFixtures.Edited(Compares()) with { Unanalyzed = [Method.Definition.Key] }, default));

    [Fact]
    public void AMethodThatComparesATypeIsNamedBeforeItsContribution() =>
        Assert.Equal($"{Method.CanonicalName} compares a Type with typeof, which only a full compile decides",
            Find(EditedMethodFixtures.Edited(Compares()), default));

    [Fact]
    public void AMethodThatAddsWhatTheProgramLacksIsNamed() =>
        Assert.Equal("lacks it", Find(EditedMethodFixtures.Edited(Analysis),
            MethodFlowContributionRecorder.Combine(new(5, 5), new(7, 7)), "lacks it"));

    [Fact]
    public void RejectsAMissingFinder() =>
        Assert.Equal("missingItems", Assert.Throws<ArgumentNullException>(() => new ContributionObstacleFinder(null!)).ParamName);

    private static ReachableMethodAnalysis Compares() => Analysis with { TypeSwitchGroups = [new(null!, -1, Analysis.Instructions, [], [])] };

    private static string? Find(EditedMethods analyzed, InputFingerprint before, string? missing = null)
    {
        static CompilationInputs Inputs(ulong body) => new([new("App", new(body, body), new(new(1, 1),
            new Dictionary<int, InputFingerprint> { [0x06000001] = new(body, body) }.ToFrozenDictionary()))]);
        var previous = Inputs(1) with
        {
            Contributions = new Dictionary<string, MethodContributionRecord>
            {
                [Method.CanonicalName] = new("App", 0x06000001, before),
            }.ToFrozenDictionary(),
        };
        return new ContributionObstacleFinder(new Missing(missing)).Find(analyzed,
            new("units", previous, Inputs(2), new CompilationInputComparer(new AssemblyInputComparer()).Compare(previous, Inputs(2))));
    }

    private sealed class Missing(string? obstacle) : IMissingProgramItemFinder
    {
        public string? Find(IEnumerable<ReachableMethodAnalysis> edited, IReadOnlySet<InputFingerprint> program) => obstacle;
    }
}
