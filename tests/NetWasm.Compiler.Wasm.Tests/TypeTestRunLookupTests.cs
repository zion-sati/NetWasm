// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using Xunit;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class TypeTestRunLookupTests
{
    private static readonly CliTypeIdentity Shape = Named("Shape");

    // A thousand sites that test for one type share its runs, which are planned once and only if a site is emitted.
    [Fact]
    public void ATypesRunsArePlannedOnceAtTheFirstTest()
    {
        var planner = new CountingPlanner();
        var lookup = new TypeTestRunLookup([new("one", 0, Shape, [Shape]), new("two", 4, Shape, [Shape]), new("two", 8, Named("Other"), [])], planner);
        Assert.Empty(planner.Planned);

        Assert.True(lookup.TryGetValue(Shape.CanonicalName, out var first));
        Assert.True(lookup.TryGetValue(Shape.CanonicalName, out var second));

        Assert.Same(first, second);
        Assert.Equal(Shape, Assert.Single(planner.Planned));
    }

    [Fact]
    public void ATypeNoSiteTestsForHasNoRuns()
    {
        Assert.False(new TypeTestRunLookup([], new CountingPlanner()).TryGetValue("missing", out var runs));
        Assert.Null(runs);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Equal("sites", Assert.Throws<ArgumentNullException>(() => new TypeTestRunLookup(null!, new CountingPlanner())).ParamName);
        Assert.Equal("planner", Assert.Throws<ArgumentNullException>(() => new TypeTestRunLookup([], null!)).ParamName);
    }

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(new("Tests"), "Tests", name, isValueType: false);

    private sealed class CountingPlanner : ITypeTestRunPlanner
    {
        public List<CliTypeIdentity> Planned { get; } = [];

        public TypeTestRuns Plan(CliTypeIdentity tested, ImmutableArray<CliTypeIdentity> matching)
        {
            Planned.Add(tested);
            return new([], []);
        }
    }
}
