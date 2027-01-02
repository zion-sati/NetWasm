// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests;

public sealed class StaticDataLayoutProviderTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void PublishesStaticFactsAndRejectsUnassignedStrings(WasmTarget target)
    {
        var layout = new StringLayout(64, 5, 8);
        var segment = new DataSegment(64, [1, 2, 3]);
        var data = new ManagedStaticData(256, [], [],
            ImmutableDictionary<string, StringLayout>.Empty.Add("hello", layout),
            [], [segment], [], [], [], [32])
        {
            TypeTableAddress = 128,
            StaticRootTableAddress = 192,
            StringLiteralsStart = 64,
            StringLiteralsEnd = 84,
        };
        var factory = new StaticDataLayoutProviderFactory();
        var provider = ((IStaticDataLayoutProviderFactory)factory).Create(
            MemberDescriptorLayoutProviderTests.Snapshot(target, data));

        Assert.Equal(layout, provider.GetStringLayout("hello"));
        Assert.Equal(256, provider.StaticDataEnd);
        Assert.Equal(192, provider.StaticRootTableAddress);
        Assert.Equal(segment, Assert.Single(provider.DataSegments));
        Assert.Equal(128, provider.TypeTableAddress.Value);
        Assert.Equal((64, 84), (provider.StringLiteralsStart.Value, provider.StringLiteralsEnd.Value));
        Assert.IsNotAssignableFrom<IMemberDescriptorLayout>(provider);
        var error = Assert.Throws<CompilerException>(() =>
            provider.GetStringLayout("missing"));
        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
    }

    [Fact]
    public void RejectsMissingSnapshotBeforePublishingAProvider()
    {
        var factory = new StaticDataLayoutProviderFactory();

        var error = Assert.Throws<ArgumentNullException>(() =>
            ((IStaticDataLayoutProviderFactory)factory).Create(null!));

        Assert.Equal("snapshot", error.ParamName);
    }
}
