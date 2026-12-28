// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class MovedSuspensionFinderTests
{
    private static readonly RunningProgram Running = new([1], "running", new(), null!, []);
    private readonly Parts _parts = new();

    // A method the running program never waited in has nothing to keep, however it waits now.
    [Fact]
    public void NamesTheFirstMethodWhoseWaitingCallsCannotGoOn()
    {
        var methods = Enumerable.Range(1, 3).Select(SoleAllocatedTypeFixtures.Trivial).ToArray();
        var program = SoleAllocatedTypeFixtures.Program(methods);
        var running = CompilationInputs.Empty with
        {
            Suspensions = methods[1..].ToFrozenDictionary(method => method.Method.CanonicalName, _ => ImmutableArray.Create(default(SuspensionPoint))),
        };

        _parts.Kept = true;
        Assert.Null(Finder().Find(new(running, Running, program)));
        _parts.Kept = false;
        Assert.Equal($"the edit changes where {methods[1..].Select(method => $"name of {method.Method.DeclaringType.CanonicalName}.{method.Method.Definition.Name}").Min(StringComparer.Ordinal)} waits, " +
            "and a call of it may be waiting there", Finder().Find(new(running, Running, program)));
        Assert.Null(Finder().Find(new(CompilationInputs.Empty, Running, program)));
    }

    [Fact]
    public void ComparesHowTheMethodWaitedWithHowItWaitsNow()
    {
        var method = SoleAllocatedTypeFixtures.Trivial();
        ImmutableArray<SuspensionPoint> before = [new(1, "Call Fetch", "")], now = [new(1, "Call Store", "")];
        static FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Waits(string name, ImmutableArray<SuspensionPoint> points) =>
            new Dictionary<string, ImmutableArray<SuspensionPoint>> { [name] = points }.ToFrozenDictionary();

        Finder().Find(new(CompilationInputs.Empty with { Suspensions = Waits(method.Method.CanonicalName, before) }, Running,
            SoleAllocatedTypeFixtures.Program(method) with { Suspensions = Waits(method.Method.CanonicalName, now) }));

        Assert.Equal((before, now), _parts.Compared);
    }

    [Fact]
    public void RequiresItsArgumentsAndCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new MovedSuspensionFinder(null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new MovedSuspensionFinder(_parts, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private MovedSuspensionFinder Finder() => new(_parts, _parts);

    private sealed class Parts : ISuspensionChangeClassifier, ISourceMethodNamer
    {
        public bool Kept { get; set; }

        public (ImmutableArray<SuspensionPoint> Before, ImmutableArray<SuspensionPoint> Now) Compared { get; private set; }

        public bool Keeps(ImmutableArray<SuspensionPoint> before, ImmutableArray<SuspensionPoint> now)
        {
            Compared = (before, now);
            return Kept;
        }

        public string Name(string type, string method) => $"name of {type}.{method}";
    }
}
