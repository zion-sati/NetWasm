// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Suspensions;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// What keeps an edited method from adding to the program what it added in the last compile.
public sealed class ContributionObstacleFinderTests
{
    private static readonly MethodInstanceModel Method = EditedMethodFixtures.Method(0x06000001);
    private static readonly ReachableMethodAnalysis Analysis = EditedMethodFixtures.Analysis(Method);
    private static readonly UnitProgramFacts Program = EditedMethodFixtures.Program(Method);

    [Fact]
    public void AMethodThatAddsWhatItAddedIsNoObstacle() =>
        Assert.Null(Find(EditedMethodFixtures.Edited(Analysis), new(7, 7)));

    [Fact]
    public void AMethodThatContributesSomethingElseIsNamed() =>
        Assert.Equal($"{Method.CanonicalName} changed what it adds to the program",
            Find(EditedMethodFixtures.Edited(Analysis), new(8, 8)));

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
        Assert.Equal("lacks it", Find(EditedMethodFixtures.Edited(Analysis), new(7, 7), "lacks it"));

    [Fact]
    public void RejectsAMissingCollaborator()
    {
        Assert.Equal("missingItems", Assert.Throws<ArgumentNullException>(() => new ContributionObstacleFinder(null!, new Waits([]), new SuspensionChangeClassifier())).ParamName);
        Assert.Equal("suspensions", Assert.Throws<ArgumentNullException>(() => new ContributionObstacleFinder(new Missing(null), null!, new SuspensionChangeClassifier())).ParamName);
        Assert.Equal("changes", Assert.Throws<ArgumentNullException>(() => new ContributionObstacleFinder(new Missing(null), new Waits([]), null!)).ParamName);
    }

    // A call may wait at a place that the last compile recorded, and at no other.
    [Fact]
    public void AMethodThatWaitsAtOtherPlacesIsNamed()
    {
        var waits = new SuspensionPoint(1, "Call Fetch", "");

        Assert.Equal($"{Method.CanonicalName} waits at other places", Find(EditedMethodFixtures.Edited(Analysis), new(7, 7), before: [waits]));
        Assert.Null(Find(EditedMethodFixtures.Edited(Analysis), new(7, 7), now: [waits]));
        Assert.Null(Find(EditedMethodFixtures.Edited(Analysis), new(7, 7), before: [waits], now: [waits, waits with { Place = "Call Later" }]));
        Assert.Null(Find(EditedMethodFixtures.Edited(Analysis), new(7, 7), before: [waits], now: [waits]));
    }

    private static ReachableMethodAnalysis Compares() => Analysis with { TypeSwitchGroups = [new(null!, -1, Analysis.Instructions, [], [])] };

    // A method an edit adds adds something new by being there; what else it needs is held to the program all the same.
    [Fact]
    public void AnAppendedMethodIsHeldToWhatTheProgramHas()
    {
        Assert.Null(Find(EditedMethodFixtures.Edited(Analysis), new(8, 8), appended: Method));
        Assert.Equal("lacks it", Find(EditedMethodFixtures.Edited(Analysis), new(8, 8), "lacks it", Method));
    }

    private static string? Find(EditedMethods analyzed, InputFingerprint contributed, string? missing = null, MethodInstanceModel? appended = null,
        SuspensionPoint[]? before = null, SuspensionPoint[]? now = null)
    {
        static CompilationInputs Inputs(ulong body) => new([new("App", new(body, body), new(new(1, 1),
            new Dictionary<int, InputFingerprint> { [0x06000001] = new(body, body) }.ToFrozenDictionary()))]);
        var previous = Inputs(1) with
        {
            Contributions = new Dictionary<string, MethodContributionRecord>
            {
                [Method.CanonicalName] = new("App", 0x06000001, contributed),
            }.ToFrozenDictionary(),
            Suspensions = before is null ? FrozenDictionary<string, ImmutableArray<SuspensionPoint>>.Empty
                : new Dictionary<string, ImmutableArray<SuspensionPoint>> { [Method.CanonicalName] = [.. before] }.ToFrozenDictionary(),
        };
        // A method an edit adds is no body of the last compile's that changed.
        var current = Inputs(appended is null ? 2UL : 1UL);
        return new ContributionObstacleFinder(new Missing(missing), new Waits([.. now ?? []]), new SuspensionChangeClassifier()).Find(
            EditedMethodFixtures.Written(analyzed, appended is null ? [] : [appended]), Program,
            new("units", previous, current, new CompilationInputComparer(new AssemblyInputComparer()).Compare(previous, current)), EditedMethodFixtures.Metadata());
    }

    private sealed class Waits(ImmutableArray<SuspensionPoint> points) : ISuspensionPointReader
    {
        public ImmutableArray<SuspensionPoint> Read(CilMethodBody body, IFieldRepository fields) => points;
    }

    private sealed class Missing(string? obstacle) : IMissingProgramItemFinder
    {
        public string? Find(EditedMethods edited, IReadOnlySet<InputFingerprint> items, UnitProgramFacts program,
            ProgramMetadataServices metadata)
        {
            Assert.Same(Program, program);
            return obstacle;
        }
    }
}
