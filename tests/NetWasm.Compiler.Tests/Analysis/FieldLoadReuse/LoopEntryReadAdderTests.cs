// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class LoopEntryReadAdderTests
{
    private readonly Steps _steps = new();
    private readonly FieldLoadPlan _plan = new(Body(new CilBuilder().Return()),
        new Dictionary<int, FieldLoadRead> { [2] = new(Key(null, S), Integer), [5] = new(Key(null, S), Integer), [8] = new(Key(null, S), Integer) },
        new Dictionary<int, FieldLoadKey>(), new HashSet<int> { 8 });

    private LoopEntryReadAdder Adder() => new(_steps, _steps, _steps);

    [Fact]
    public void WithoutALoopThatStartsWithAReadThePlanStays()
    {
        Assert.Same(_plan, Adder().Add(_plan));
        // One that finds its value already needs no copy.
        Assert.Equal([2, 5], _steps.Asked);
        Assert.Empty(_steps.Written);
        Assert.Throws<ArgumentNullException>(() => Adder().Add(null!));
    }

    [Fact]
    public void ReadsThatAllSpareTheirLoopsAreKept()
    {
        _steps.Found = new() { [1] = 2, [4] = 5 };
        _steps.Spared = [1, 4];

        var added = Adder().Add(_plan);

        Assert.Equal([[1, 4]], _steps.Written);
        Assert.Equal([101, 104], added.Reused.Order());
    }

    [Fact]
    public void AReadItsLoopStillMakesGoesAwayAgain()
    {
        _steps.Found = new() { [1] = 2, [4] = 5 };
        _steps.Spared = [4];

        var added = Adder().Add(_plan);

        Assert.Equal([[1, 4], [4]], _steps.Written);
        Assert.Equal([104], added.Reused);
    }

    [Fact]
    public void WhereNoLoopIsSparedThePlanStays()
    {
        _steps.Found = new() { [1] = 2 };

        Assert.Same(_plan, Adder().Add(_plan));
        Assert.Equal([[1]], _steps.Written);
    }

    // The read of the loop that starts at an index goes to that index and a hundred.
    private sealed class Steps : ILoopEntryReadFinder, ILoopEntryReadWriter, IFieldLoadPlanner
    {
        public Dictionary<int, int> Found { get; set; } = [];
        public HashSet<int> Spared { get; set; } = [];
        public int[] Asked { get; private set; } = [];
        public List<int[]> Written { get; } = [];

        public IReadOnlyDictionary<int, int> Find(CilMethodBody body, IReadOnlyCollection<int> reads)
        {
            Asked = [.. reads.Order()];
            return Found;
        }

        public LoopEntryReads Write(FieldLoadPlan plan, IReadOnlyDictionary<int, int> reads)
        {
            Written.Add([.. reads.Keys.Order()]);
            return new(plan.Body, reads.Keys.ToDictionary(static start => start, static start => start + 100));
        }

        public FieldLoadPlan Plan(CilMethodBody body) => new(body, new Dictionary<int, FieldLoadRead>(), new Dictionary<int, FieldLoadKey>(),
            Written[^1].Where(Spared.Contains).Select(static start => start + 100).ToHashSet());
    }
}
