// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;
using NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests;

public sealed class ManagedByRefEffectAnalyzerTests
{
    [Fact]
    public void AMethodWithNoCandidatesHasNoEffectsAndIsNotRead()
    {
        var bodies = new FixedBodies(_ => throw new InvalidOperationException());

        var effects = Create(new FixedCandidates(), bodies).Analyze(Request("Only"));

        Assert.Same(ManagedByRefMethodEffects.Empty, effects.Methods["Only"]);
        Assert.Empty(effects.Callees);
    }

    [Fact]
    public void OnlyTheCallersOfAGrownMethodAreReadAgain()
    {
        // Middle calls Leaf and Top calls Middle; each has its callee's effects.
        var bodies = new FixedBodies(request => request.Identity switch
        {
            "Leaf" => new(ByRefFixtures.Effects([0], [], []), new HashSet<string>()),
            "Middle" => new(Known(request, "Leaf"), new HashSet<string> { "Leaf" }),
            _ => new(Known(request, "Middle"), new HashSet<string> { "Middle" }),
        });

        var effects = Create(new FixedCandidates(0), bodies).Analyze(Request("Leaf", "Middle", "Top"));

        Assert.Equal(3, effects.Methods.Count);
        Assert.All(effects.Methods.Values, method => ByRefFixtures.AssertEffects(method, [0], [], []));
        Assert.Equal(1, bodies.Requests.Count(request => request.Identity == "Leaf"));
        Assert.Equal(2, bodies.Requests.Count(request => request.Identity == "Middle"));
        Assert.Equal(2, bodies.Requests.Count(request => request.Identity == "Top"));
        Assert.Empty(effects.Callees["Leaf"]);
        Assert.Equal(["Leaf"], effects.Callees["Middle"]);
        Assert.Equal(["Middle"], effects.Callees["Top"]);
    }

    [Fact]
    public void EveryCallerOfAGrownMethodIsReadAgain()
    {
        var bodies = new FixedBodies(request => request.Identity == "Leaf"
            ? new(ByRefFixtures.Effects([], [1], []), new HashSet<string>())
            : new(Known(request, "Leaf"), new HashSet<string> { "Leaf" }));

        var effects = Create(new FixedCandidates(1), bodies).Analyze(Request("Leaf", "First", "Second"));

        ByRefFixtures.AssertEffects(effects.Methods["First"], [], [1], []);
        ByRefFixtures.AssertEffects(effects.Methods["Second"], [], [1], []);
    }

    // A method called by its definition is known by its canonical name, like every other.
    [Fact]
    public void AMethodOfTheProgramIsReadByItsCanonicalName()
    {
        var bodies = new FixedBodies(_ => new(ByRefFixtures.Effects([], [], [0]), new HashSet<string>()));
        var body = ByRefFixtures.Empty();
        var request = Request() with
        {
            Methods = ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(body.Method.Definition.Key, body),
        };

        var effects = Create(new FixedCandidates(0), bodies).Analyze(request);

        ByRefFixtures.AssertEffects(effects.Methods[body.Method.CanonicalName], [], [], [0]);
        Assert.Equal(body.Method.CanonicalName, bodies.Requests[0].DirectIdentities[body.Method.Definition.Key]);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var candidates = new FixedCandidates();
        var bodies = new FixedBodies(_ => throw new InvalidOperationException());
        var work = new IndexedWorkExecutor(LargeStackWorkRunnerFactory.Shared);

        Assert.Throws<ArgumentNullException>(() => new ManagedByRefEffectAnalyzer(null!, bodies, work, 1));
        Assert.Throws<ArgumentNullException>(() => new ManagedByRefEffectAnalyzer(candidates, null!, work, 1));
        Assert.Throws<ArgumentNullException>(() => new ManagedByRefEffectAnalyzer(candidates, bodies, null!, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManagedByRefEffectAnalyzer(candidates, bodies, work, 0));
        Assert.Throws<ArgumentNullException>(() => Create(candidates, bodies).Analyze(null!));
    }

    private static ManagedByRefEffectAnalyzer Create(IByRefArgumentFinder arguments, IByRefBodyAnalyzer bodies) =>
        new(arguments, bodies, new IndexedWorkExecutor(LargeStackWorkRunnerFactory.Shared), 1);

    private static ManagedByRefMethodEffects Known(ByRefBodyRequest request, string method)
    {
        Assert.True(request.Effects.TryGetValue(method, out var effects));
        return effects;
    }

    // The fakes read no body, so the methods share one.
    private static ManagedByRefEffectAnalysisRequest Request(params string[] methods) =>
        new(ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty,
            methods.ToImmutableDictionary(method => method, _ => ByRefFixtures.Empty()),
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty);
}
