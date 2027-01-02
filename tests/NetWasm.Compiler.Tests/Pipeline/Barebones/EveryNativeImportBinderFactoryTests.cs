// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class EveryNativeImportBinderFactoryTests
{
    // Every library a barebones import names is one it may not link, which its checker reports.
    [Fact]
    public void NoLibraryLimitsWhatBinds()
    {
        var asked = new List<object?[]>();
        var binder = StageFixtures.Silent<INativeImportBinder>();

        var created = new EveryNativeImportBinderFactory(StageFixtures.Recording<INativeImportBinderFactory>(asked, binder)).Create(["linked"]);

        Assert.Same(binder, created);
        Assert.Null(Assert.Single(Assert.Single(asked)));
    }

    [Fact]
    public void NeedsTheOrdinaryBinders() =>
        Assert.Throws<ArgumentNullException>("binders", () => new EveryNativeImportBinderFactory(null!));
}
