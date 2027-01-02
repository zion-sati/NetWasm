// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class FieldLoadReuserTests
{
    private readonly Steps _steps = new();
    private readonly CilMethodBody _body = Body(new CilBuilder().Return());

    private FieldLoadReuser Reuser(bool enabled = true) => new(_steps, _steps, _steps, enabled);

    [Fact]
    public void ADisabledReuserAsksNothing()
    {
        Assert.Same(_body, Reuser(enabled: false).Rewrite(_body));
        Assert.Null(_steps.Planned);
    }

    [Fact]
    public void WithNothingToReuseTheBodyStays()
    {
        Assert.Same(_body, Reuser().Rewrite(_body));
        Assert.Same(_body, _steps.Planned);
    }

    [Fact]
    public void ThePlanWithTheLoopsReadsIsWritten()
    {
        _steps.Reused.Add(0);

        Assert.Same(_steps.Written, Reuser().Rewrite(_body));
        Assert.Same(_steps.WithReads, _steps.Source);
        Assert.Throws<ArgumentNullException>(() => Reuser().Rewrite(null!));
    }

    private sealed class Steps : IFieldLoadPlanner, ILoopEntryReadAdder, IFieldLoadCacheWriter
    {
        public HashSet<int> Reused { get; } = [];
        public CilMethodBody? Planned { get; private set; }
        public CilMethodBody WithReads { get; } = Body(new CilBuilder().Return());
        public CilMethodBody? Source { get; private set; }
        public CilMethodBody Written { get; } = Body(new CilBuilder().Return());

        public FieldLoadPlan Plan(CilMethodBody body)
        {
            Planned = body;
            return new(body, new Dictionary<int, FieldLoadRead>(), new Dictionary<int, FieldLoadKey>(), new HashSet<int>());
        }

        public FieldLoadPlan Add(FieldLoadPlan plan) => plan with { Body = WithReads, Reused = Reused };

        public CilMethodBody Write(CilMethodBody body, IReadOnlyDictionary<int, FieldLoadRead> reads,
            IReadOnlyDictionary<int, FieldLoadKey> stores, IReadOnlySet<int> reused)
        {
            Source = body;
            return Written;
        }
    }
}
