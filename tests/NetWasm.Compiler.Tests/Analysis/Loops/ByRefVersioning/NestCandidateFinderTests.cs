// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class NestCandidateFinderTests
{
    [Fact]
    public void KeepsTheLoopsThatCarryAnothersReads()
    {
        var body = Body(Loop());
        var counted = Counted(Loop());
        var single = new ByRefCandidate(3, 15, 17, counted, [], [new(5, 7, null, 0)], []);
        var nest = new ByRefCandidate(3, 15, 17, counted, [], [], [new(counted, [new(5, 7, null, 0)], 0)]);

        Assert.Equal([nest], new NestCandidateFinder(new Candidates(single, nest)).Find(body, Indices(body), Targets(body)));
    }

    [Fact]
    public void RequiresItsFinder() => Assert.Throws<ArgumentNullException>(() => new NestCandidateFinder(null!));

    private sealed class Candidates(params ByRefCandidate[] candidates) : IByRefCandidateFinder
    {
        public List<ByRefCandidate> Find(CilMethodBody body, Dictionary<int, int> indices, HashSet<int> targets) => [.. candidates];
    }
}
