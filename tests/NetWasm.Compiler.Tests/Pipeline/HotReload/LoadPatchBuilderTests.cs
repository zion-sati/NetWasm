// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class LoadPatchBuilderTests
{
    private readonly List<object?[]> _read = [];
    private readonly List<object?[]> _written = [];
    private readonly ModuleCompilationResult _module = new([1], StageFixtures.Manifest, 64) { PatchLedger = new(20, 32, 1, 10, 20) };

    // The data is what the module has now, wherever an edit since the base changed some.
    [Fact]
    public void AProgramThatStartsFromTheBaseTakesAllThatChangedSince()
    {
        Assert.Equal([9], Builder().Build(_module with { BaseChanges = new("base", [5, 7], [new(2, 3), new(9, 1)], 4) }));

        Assert.Equal([_module.ApplicationModule, 32], Assert.Single(_read));
        var request = Assert.IsType<PatchModuleRequest>(Assert.Single(Assert.Single(_written)));
        Assert.Same(_module.ApplicationModule, request.Module);
        Assert.Equal([5, 7, 4], request.Functions);
        Assert.Equal([(2, "2,3,4"), (9, "9")], request.Data.Select(static segment => (segment.Address, string.Join(',', segment.Data))));
        // The program's first entry runs the initializer, once the host has the program's memory.
        Assert.Empty(request.StartCalls);
        Assert.Empty(request.StartData);
    }

    [Fact]
    public void TheBasesOwnInitializerServesEditsThatRegisterNothing()
    {
        Builder().Build(_module with { BaseChanges = new("base", [5], [], null) });

        var request = Assert.IsType<PatchModuleRequest>(Assert.Single(Assert.Single(_written)));
        Assert.Equal([5], request.Functions);
        Assert.Empty(request.StartCalls);
    }

    [Fact]
    public void ABaseHasNone()
    {
        Assert.Null(Builder().Build(_module));
        Assert.Empty(_read);
        Assert.Empty(_written);
    }

    [Fact]
    public void NullsAreRefused()
    {
        var (images, patches) = (StageFixtures.Silent<IStaticImageReader>(), StageFixtures.Silent<IPatchModuleWriter>());
        Assert.Throws<ArgumentNullException>("images", () => new LoadPatchBuilder(null!, patches));
        Assert.Throws<ArgumentNullException>("patches", () => new LoadPatchBuilder(images, null!));
        Assert.Throws<ArgumentNullException>("module", () => new LoadPatchBuilder(images, patches).Build(null!));
    }

    private LoadPatchBuilder Builder() => new(
        StageFixtures.Recording<IStaticImageReader>(_read, Enumerable.Range(0, 32).Select(static value => (byte)value).ToArray()),
        StageFixtures.Recording<IPatchModuleWriter>(_written, new byte[] { 9 }));
}
