// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class FieldLoadPlannerTests
{
    private readonly Steps _steps = new();
    private readonly CilMethodBody _body = Body(new CilBuilder().Return());

    private FieldLoadPlanner Planner() => new(new ControlFlowGraphBuilderFactory().Create(), _steps, _steps, _steps, _steps,
        _steps, _steps);

    private static FieldLoadRead Static() => new(Key(null, S), Integer);

    [Fact]
    public void WithoutASecondAccessOfAReadFieldNoReuseIsLookedFor()
    {
        _steps.Reads[0] = Static();
        _steps.Stores[1] = Key(null, Y);
        _steps.Stores[2] = Key(null, Y);

        var plan = Planner().Plan(_body);

        Assert.Equal((_body, _steps.Reads, _steps.Stores), (plan.Body, plan.Reads, plan.Stores));
        Assert.Empty(plan.Reused);
        Assert.False(_steps.Searched);
    }

    [Fact]
    public void ThePlanHasTheReadsThatFindTheirValue()
    {
        _steps.Reads[0] = Static();
        _steps.Stores[1] = Key(null, S);
        _steps.Reused.Add(0);

        var plan = Planner().Plan(_body);

        Assert.Equal((_body, _steps.Reads, _steps.Stores, _steps.Reused), (plan.Body, plan.Reads, plan.Stores, plan.Reused));
        // The read and the store of one field make one key available.
        Assert.Equal([(0, 0), (1, 0)], _steps.Made.Select(static made => (made.Key, made.Value)).Order());
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!));
    }

    private sealed class Steps : IFieldLoadEffectsFactory, IExceptionalFlowFinder, IFieldLoadScanner, IFieldLoadReadFinder,
        IFieldLoadStoreFinder, IAvailableFieldReadFinder, IFieldLoadEffects
    {
        public Dictionary<int, FieldLoadRead> Reads { get; } = [];
        public Dictionary<int, FieldLoadKey> Stores { get; } = [];
        public HashSet<int> Reused { get; } = [];
        public IReadOnlyDictionary<int, int> Made { get; private set; } = new Dictionary<int, int>();
        public bool Searched { get; private set; }

        public IFieldLoadEffects Create(CilMethodBody body) => this;
        public FieldLoadEffect Of(int index) => FieldLoadEffect.None.Instance;
        public ExceptionalFlow Find(ControlFlowGraph graph) => new([], [], []);

        public FieldLoadScan Scan(CilMethodBody body, ControlFlowGraph graph, ExceptionalFlow flow) =>
            new([], [], new HashSet<(bool, int)>(), []);

        Dictionary<int, FieldLoadRead> IFieldLoadReadFinder.Find(CilMethodBody body, FieldLoadScan scan) => Reads;

        Dictionary<int, FieldLoadKey> IFieldLoadStoreFinder.Find(CilMethodBody body, FieldLoadScan scan) => Stores;

        public HashSet<int> Find(ControlFlowGraph graph, ExceptionalFlow flow, ImmutableArray<CilInstruction> instructions,
            IFieldLoadEffects effects, FieldLoadAvailability nothing, IReadOnlyDictionary<int, int> made,
            IReadOnlyCollection<int> reads)
        {
            (Searched, Made) = (true, made);
            return Reused;
        }
    }
}
