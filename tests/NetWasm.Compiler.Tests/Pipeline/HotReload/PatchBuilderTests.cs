// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class PatchBuilderTests
{
    private readonly List<object?[]> _written = [];
    private readonly ModuleCompilationResult _module = new([1], StageFixtures.Manifest, 64) { SlottedFunctions = [3, 5, 7] };

    [Fact]
    public void AServedEditsFunctionsAndDataArePatched()
    {
        var data = new DataSegment(16, [4]);

        Assert.Equal([9], Builder().Build(_module with { PatchContent = new([5, 7], [data]) }));

        var request = Assert.IsType<PatchModuleRequest>(Assert.Single(Assert.Single(_written)));
        Assert.Equal([1], request.Module);
        Assert.Equal([5, 7], request.Functions);
        Assert.Equal([data], request.Data);
    }

    // The runtime registers what the edit added before it names symbols of it.
    [Fact]
    public void WhatTheRuntimeIsToldIsInThePatchsStart()
    {
        var (registration, naming, name) = (new PatchStartCall(1, []), new PatchStartCall(2, []), new DataSegment(32, [5]));

        Builder().Build(_module with { PatchContent = new([5], []) { Registrations = [registration], Names = new([naming], [name]) } });

        var request = Assert.IsType<PatchModuleRequest>(Assert.Single(Assert.Single(_written)));
        Assert.Equal([registration, naming], request.StartCalls);
        Assert.Equal([name], request.StartData);
        Assert.Empty(request.Data);
    }

    // A full compile has no content, and the running program calls function 4 directly.
    [Fact]
    public void WhatARunningProgramCannotTakeHasNoPatch()
    {
        Assert.Null(Builder().Build(_module));
        Assert.Null(Builder().Build(_module with { PatchContent = new([4, 5], []) }));
        Assert.Empty(_written);
    }

    [Fact]
    public void NullsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("patches", () => new PatchBuilder(null!));
        Assert.Throws<ArgumentNullException>("module", () => Builder().Build(null!));
    }

    private PatchBuilder Builder() => new(StageFixtures.Recording<IPatchModuleWriter>(_written, new byte[] { 9 }));
}
