// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures;

namespace NetWasm.Compiler.Tests.Analysis.EditedMethods;

public sealed class FoldedComparisonFinderTests
{
    private static readonly CliTypeIdentity Folded = Type("Folded"), Other = Type("Other");

    [Fact]
    public void AComparisonWithAFoldedTypeIsFalse()
    {
        Assert.Equal([1, 2], Found((Other, -1), (Folded, -1), (Folded, 0), (Other, -1)));
        Assert.Empty(Found((Other, -1)));
        Assert.Empty(Found());
    }

    // The code that the outer one guards goes, whatever it compares.
    [Fact]
    public void AComparisonBehindAFoldedOneGoesWithIt() => Assert.Equal([0], Found((Folded, -1), (Folded, 0), (Other, 0), (Folded, 2)));

    [Fact]
    public void NeedsItsInputs()
    {
        var hasher = new ProgramItemHasher();
        Assert.Throws<ArgumentNullException>("items", () => new FoldedComparisonFinder(null!, hasher));
        Assert.Throws<ArgumentNullException>("hasher", () => new FoldedComparisonFinder(new HashSet<InputFingerprint>(), null!));
        Assert.Throws<ArgumentNullException>("method", () => new FoldedComparisonFinder(new HashSet<InputFingerprint>(), hasher).Find(null!));
    }

    private static int[] Found(params (CliTypeIdentity Type, int Parent)[] compared)
    {
        var hasher = new ProgramItemHasher();
        var analysis = EditedMethodFixtures.Analysis(Method(1, "Compares"));
        TypeSwitchGroup[] groups = [.. compared.Select(group => new TypeSwitchGroup(new(group.Type, [], []), group.Parent, analysis.Instructions, [], []))];
        // The program names Other too, which says nothing about its comparisons.
        var items = new HashSet<InputFingerprint> { hasher.Hash(ProgramItemKinds.FoldedTypes, Folded.CanonicalName), hasher.Hash(ProgramItemKinds.TypeObjects, Other.CanonicalName) };
        return [.. new FoldedComparisonFinder(items, hasher).Find(analysis with { TypeSwitchGroups = [.. groups] })
            .Select(found => Array.FindIndex(groups, group => ReferenceEquals(group, found)))];
    }

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(new("App"), "", name, false);
}
