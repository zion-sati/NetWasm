// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Suspensions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class SuspensionCollectorTests
{
    private static readonly SuspensionPoint Point = new(1, "Call Fetch", "");

    [Fact]
    public void ListsTheMethodsOfTheseAssembliesThatWait()
    {
        var waits = SoleAllocatedTypeFixtures.Trivial(1);
        var program = SoleAllocatedTypeFixtures.Program(waits, SoleAllocatedTypeFixtures.Trivial(2));
        var collector = new SuspensionCollector(new Points(waits.Method.CanonicalName));

        var collected = Assert.Single(collector.Collect(program, new HashSet<string> { waits.Method.Definition.Key.Assembly.Name }, ValidationTestData.Fields()));

        Assert.Equal(waits.Method.CanonicalName, collected.Key);
        Assert.Equal([Point], collected.Value);
        Assert.Empty(collector.Collect(program, new HashSet<string> { "Other" }, ValidationTestData.Fields()));
    }

    [Fact]
    public void RequiresItsArgumentsAndReader()
    {
        var collector = new SuspensionCollector(new Points(""));
        var program = SoleAllocatedTypeFixtures.Program(SoleAllocatedTypeFixtures.Trivial());

        Assert.Throws<ArgumentNullException>(() => new SuspensionCollector(null!));
        Assert.Throws<ArgumentNullException>(() => collector.Collect(null!, new HashSet<string>(), ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>(() => collector.Collect(program, null!, ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>(() => collector.Collect(program, new HashSet<string>(), null!));
    }

    // Only the named method waits.
    private sealed class Points(string name) : ISuspensionPointReader
    {
        public ImmutableArray<SuspensionPoint> Read(CilMethodBody body, IFieldRepository fields) => body.MethodInstance!.CanonicalName == name ? [Point] : [];
    }
}
