// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

public sealed class EnumMetadataBuilderFactoryTests
{
    [Fact]
    public void TheBuilderWritesTheStatesEnumsWhereTheAllocatorSays()
    {
        var state = new ManagedStaticDataBuildState { Space = new(100) };
        var mark = CliTypeIdentity.Named(new("App"), "", "Mark", true);
        state.Strings.Add("One", new(40, 3, 8));
        state.PendingEnumMetadata.Add(mark, new(new(new("App"), 0x02000002), mark, 7, CliTypeIdentity.FromStackKind(CliValueKind.I4), false, false, [new("One", 1)],
            EnumMetadataPayload.Values | EnumMetadataPayload.Names | EnumMetadataPayload.RuntimeDescriptor));

        new EnumMetadataBuilderFactory().Create(state, new StaticDataAllocator(state.Space), WasmTargetLayout.Wasm32).Build();

        var layout = Assert.Single(state.EnumMetadata);
        Assert.Equal((7, 104, 40), (layout.TypeId.Value, layout.Address.Value, Assert.Single(layout.Members).NameLayout.Address.Value));
        Assert.Equal(104, Assert.Single(state.Segments).Address);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (factory, state) = (new EnumMetadataBuilderFactory(), new ManagedStaticDataBuildState { Space = new(100) });
        Assert.Throws<ArgumentNullException>("state", () => factory.Create(null!, new StaticDataAllocator(state.Space), WasmTargetLayout.Wasm32));
        Assert.Throws<ArgumentNullException>("allocator", () => factory.Create(state, null!, WasmTargetLayout.Wasm32));
        Assert.Throws<ArgumentNullException>("target", () => factory.Create(state, new StaticDataAllocator(state.Space), null!));
    }
}
