// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class FieldLoadReuserTests
{
    private readonly Steps _steps = new();
    private readonly CilMethodBody _body = Body(new CilBuilder().Return());

    private FieldLoadReuser Reuser(bool enabled = true) => new(new ControlFlowGraphBuilderFactory().Create(), _steps, _steps,
        _steps, _steps, _steps, _steps, _steps, enabled);

    private static FieldLoadRead Static() => new(Key(null, S), Integer);

    [Fact]
    public void ADisabledReuserAsksNothing()
    {
        Assert.Same(_body, Reuser(enabled: false).Rewrite(_body));
        Assert.False(_steps.Scanned);
    }

    [Fact]
    public void WithoutASecondAccessOfAReadFieldTheBodyStays()
    {
        _steps.Reads[0] = Static();
        _steps.Stores[1] = Key(null, Y);
        _steps.Stores[2] = Key(null, Y);

        Assert.Same(_body, Reuser().Rewrite(_body));
        Assert.False(_steps.Searched);
    }

    [Fact]
    public void WithNoReadAvailableTheBodyStays()
    {
        _steps.Reads[0] = Static();
        _steps.Stores[1] = Key(null, S);

        Assert.Same(_body, Reuser().Rewrite(_body));
        Assert.True(_steps.Searched);
    }

    [Fact]
    public void AnAvailableReadIsWritten()
    {
        _steps.Reads[0] = Static();
        _steps.Stores[1] = Key(null, S);
        _steps.Reused.Add(0);

        Assert.Same(_steps.Written, Reuser().Rewrite(_body));
        Assert.Throws<ArgumentNullException>(() => Reuser().Rewrite(null!));
    }

    private sealed class Steps : IFieldLoadEffectsFactory, IExceptionalFlowFinder, IFieldLoadScanner, IFieldLoadReadFinder,
        IFieldLoadStoreFinder, IAvailableFieldReadFinder, IFieldLoadCacheWriter, IFieldLoadEffects
    {
        public Dictionary<int, FieldLoadRead> Reads { get; } = [];
        public Dictionary<int, FieldLoadKey> Stores { get; } = [];
        public HashSet<int> Reused { get; } = [];
        public CilMethodBody Written { get; } = Body(new CilBuilder().Return());
        public bool Scanned { get; private set; }
        public bool Searched { get; private set; }

        public IFieldLoadEffects Create(CilMethodBody body) => this;
        public FieldLoadEffect Of(int index) => FieldLoadEffect.None.Instance;
        public ExceptionalFlow Find(ControlFlowGraph graph) => new([], [], []);

        public FieldLoadScan Scan(CilMethodBody body, ControlFlowGraph graph, ExceptionalFlow flow)
        {
            Scanned = true;
            return new([], [], new HashSet<(bool, int)>(), []);
        }

        Dictionary<int, FieldLoadRead> IFieldLoadReadFinder.Find(CilMethodBody body, FieldLoadScan scan) => Reads;

        Dictionary<int, FieldLoadKey> IFieldLoadStoreFinder.Find(CilMethodBody body, FieldLoadScan scan) => Stores;

        public HashSet<int> Find(ControlFlowGraph graph, ExceptionalFlow flow, ImmutableArray<CilInstruction> instructions,
            IFieldLoadEffects effects, FieldLoadAvailability nothing, IReadOnlyDictionary<int, int> made,
            IReadOnlyCollection<int> reads)
        {
            Searched = true;
            return Reused;
        }

        public CilMethodBody Write(CilMethodBody body, IReadOnlyDictionary<int, FieldLoadRead> reads,
            IReadOnlyDictionary<int, FieldLoadKey> stores, IReadOnlySet<int> reused) => Written;
    }
}
