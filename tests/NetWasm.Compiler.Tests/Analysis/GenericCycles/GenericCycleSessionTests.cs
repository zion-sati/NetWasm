// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.GenericCycles.CycleFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GenericCycles;

public sealed class GenericCycleSessionTests
{
    private static readonly MethodDefinitionModel Grow = Definition(1, "Grow");
    private static readonly MethodDefinitionModel Other = Definition(2, "Other");

    private readonly Fakes _fakes = new();

    private GenericCycleSession Session(int limit, int breadth) => new(_fakes, _fakes, _fakes, limit, breadth);

    private static MethodInstanceModel On(MethodDefinitionModel definition, int depth)
    {
        var type = Int;
        for (var level = 0; level < depth; level++)
        {
            type = Box(type);
        }
        return Instance(definition, Box(type));
    }

    [Fact]
    public void AnInstanceNoRecordedMethodLedToHasNotGrown()
    {
        var session = Session(0, 1);

        Assert.Null(session.Admit(On(Grow, 0), []));
        Assert.Null(session.Admit(On(Other, 0), ["unrecorded", On(Grow, 0).CanonicalName]));
        Assert.Equal(0, _fakes.Detections);
    }

    [Fact]
    public void AnInstanceGrownPastTheLimitIsReplaced()
    {
        var session = Session(1, 16);
        session.Admit(On(Grow, 0), []);

        Assert.Null(session.Admit(On(Grow, 1), [On(Grow, 0).CanonicalName]));
        Assert.Same(_fakes.Body, session.Admit(On(Grow, 2), [On(Grow, 1).CanonicalName]));
        // The definition's parameters are read once.
        Assert.Equal(1, _fakes.Reads);
    }

    [Fact]
    public void GrownInstancesPastTheBreadthAreReplaced()
    {
        var session = Session(8, 1);
        session.Admit(On(Grow, 0), []);

        Assert.Null(session.Admit(On(Grow, 1), [On(Grow, 0).CanonicalName]));
        Assert.Same(_fakes.Body, session.Admit(On(Grow, 2), [On(Grow, 0).CanonicalName]));
    }

    [Fact]
    public void TheRouteAlongWhichItGrewMostCounts()
    {
        var session = Session(1, 16);
        session.Admit(On(Grow, 0), []);
        session.Admit(On(Grow, 1), [On(Grow, 0).CanonicalName]);
        session.Admit(On(Other, 0), []);

        Assert.NotNull(session.Admit(On(Grow, 2), [On(Other, 0).CanonicalName, On(Grow, 1).CanonicalName]));
        Assert.Null(session.Admit(On(Grow, 3), [On(Other, 0).CanonicalName]));
    }

    [Fact]
    public void AnInstantiationThatDidNotGrowStartsOver()
    {
        var session = Session(0, 16);
        session.Admit(On(Grow, 0), []);
        _fakes.Grows = false;

        Assert.Null(session.Admit(On(Grow, 1), [On(Grow, 0).CanonicalName]));
    }

    [Fact]
    public void ArgumentsAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => Session(0, 1).Admit(null!, []));
        Assert.Throws<ArgumentNullException>(() => Session(0, 1).Admit(On(Grow, 0), null!));
        Assert.Equal("parameters", Missing(() => new GenericCycleSession(null!, _fakes, _fakes, 0, 1)));
        Assert.Equal("growth", Missing(() => new GenericCycleSession(_fakes, null!, _fakes, 0, 1)));
        Assert.Equal("bodies", Missing(() => new GenericCycleSession(_fakes, _fakes, null!, 0, 1)));

        static string? Missing(Func<object> construct) => Assert.Throws<ArgumentNullException>(construct).ParamName;
    }

    private sealed class Fakes : INamedParameterReader, IInstantiationGrowthDetector, IGenericRecursionBodyWriter
    {
        public CilMethodBody Body { get; } = new(Definition(9, "Body"), 1, [], []);
        public bool Grows { get; set; } = true;
        public int Reads { get; private set; }
        public int Detections { get; private set; }

        public ImmutableArray<bool>? Read(MethodInstanceModel method)
        {
            Reads++;
            return null;
        }

        public bool Detect(ImmutableArray<CliTypeIdentity> arguments, ImmutableArray<CliTypeIdentity> previous,
            ImmutableArray<bool>? named)
        {
            Detections++;
            return Grows;
        }

        public CilMethodBody Write(MethodInstanceModel method) => Body;
    }
}
