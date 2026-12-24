// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests;

public sealed class ManagedByRefMethodSummarizerTests
{
    [Fact]
    public void AMethodWithNoCandidatesHasNoEffectsAndIsNotRead()
    {
        var bodies = new FixedBodies(_ => throw new InvalidOperationException());

        var summary = new ManagedByRefMethodSummarizer(new FixedCandidates(), bodies).Summarize(Request());

        Assert.Same(ManagedByRefMethodEffects.Empty, summary.Effects);
        Assert.Empty(summary.Callees);
    }

    [Fact]
    public void ItsOwnEffectsAreReadAgainUntilTheyStopGrowing()
    {
        // Each reading finds the next argument written, up to argument 2.
        var bodies = new FixedBodies(request =>
        {
            Assert.True(request.Effects.TryGetValue("Self", out var own));
            var next = Math.Min(own!.WrittenArguments.Count, 2);
            return new(ByRefFixtures.Effects([next], [], []), new HashSet<string> { $"Callee{2 - next}" });
        });

        var summary = new ManagedByRefMethodSummarizer(new FixedCandidates(0, 1), bodies).Summarize(Request());

        ByRefFixtures.AssertEffects(summary.Effects, [0, 1, 2], [], []);
        Assert.Equal(["Callee0", "Callee1", "Callee2"], summary.Callees);
        Assert.Equal(4, bodies.Requests.Count);
        Assert.All(bodies.Requests, request => Assert.Equal([0, 1], request.Candidates.Order()));
    }

    [Fact]
    public void OtherMethodsEffectsAreAsKnown()
    {
        var known = ByRefFixtures.Effects([1], [], []);
        var bodies = new FixedBodies(_ => new(ManagedByRefMethodEffects.Empty, new HashSet<string>()));
        var request = Request() with { Effects = new Dictionary<string, ManagedByRefMethodEffects> { ["Other"] = known } };

        new ManagedByRefMethodSummarizer(new FixedCandidates(0), bodies).Summarize(request);

        var asked = Assert.Single(bodies.Requests);
        Assert.True(asked.Effects.TryGetValue("Other", out var effects));
        Assert.Same(known, effects);
        Assert.Equal("Self", asked.Identity);
        Assert.Same(request.Method, asked.Method);
        Assert.Same(request.Methods, asked.Bodies);
        Assert.Same(request.DirectMethods, asked.DirectIdentities);
        Assert.Same(request.DispatchCallSites, asked.DispatchCallSites);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var bodies = new FixedBodies(_ => throw new InvalidOperationException());

        Assert.Throws<ArgumentNullException>(() => new ManagedByRefMethodSummarizer(null!, bodies));
        Assert.Throws<ArgumentNullException>(() => new ManagedByRefMethodSummarizer(new FixedCandidates(), null!));
        Assert.Throws<ArgumentNullException>(() => new ManagedByRefMethodSummarizer(new FixedCandidates(), bodies).Summarize(null!));
    }

    private static ManagedByRefMethodSummaryRequest Request() =>
        new("Self", ByRefFixtures.Empty(), new HashSet<string> { "Self", "Other" }, new Dictionary<EntityKey, string>(),
            new Dictionary<string, ManagedByRefMethodEffects>(), new Dictionary<string, DispatchCallSiteModel>());
}
