// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Layout;

public sealed class BarebonesStaticDataBuilderTests
{
    private static readonly ManagedTypeLayouts Types = new([], [], [], [], new(), WasmTargetLayout.Wasm32, 0, 0, 0, 0);

    private readonly StageCapabilities _capabilities = new();

    // A preinitialized field may hold a string's address, so the strings are placed first.
    [Fact]
    public void OnlyWhatTheCodeReadsIsLaidOut()
    {
        var initializer = new EntityKey(EmissionFixtures.App, 0x06000011);
        var state = new ManagedStaticDataBuildState { Space = new(BarebonesMemory.StackSize + 1) };
        state.PreinitializedInitializers.Add(initializer);

        var data = new BarebonesStaticDataBuilder(WasmTargetLayout.Wasm32, state, _capabilities.Of<IStaticFieldStorageBuilder>(),
            _capabilities.Of<IStringDataBuilder>(), _capabilities.Of<IPreinitializedStaticDataBuilder>()).Build();

        Assert.Equal([typeof(IStaticFieldStorageBuilder), typeof(IStringDataBuilder), typeof(IPreinitializedStaticDataBuilder)],
            _capabilities.Calls.Select(static call => call.Capability));
        Assert.Equal(BarebonesMemory.StackSize + 4, data.EndAddress);
        Assert.Equal([initializer], data.PreinitializedInitializers);
        Assert.Empty(data.TypeDescriptors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABarebonesProgramsDataFollowsItsStack(bool barebones)
    {
        var asked = new List<object?[]>();
        var ordinary = StageFixtures.Silent<IManagedStaticDataBuilder>();
        var program = ValidationTestData.Program() with { Barebones = barebones };

        var builder = Create(new(StageFixtures.Recording<IManagedStaticDataBuilderFactory>(asked, ordinary)), program, Types);

        if (!barebones)
        {
            Assert.Same(ordinary, builder);
            Assert.Same(program, Assert.Single(asked)[7]);
            return;
        }
        Assert.Empty(asked);
        var data = builder.Build();
        Assert.Equal(BarebonesMemory.StackSize, data.EndAddress);
        Assert.Empty(data.Segments);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var factory = new BarebonesStaticDataBuilderFactory(StageFixtures.Silent<IManagedStaticDataBuilderFactory>());
        Assert.Throws<ArgumentNullException>("builders", () => new BarebonesStaticDataBuilderFactory(null!));
        Assert.Throws<ArgumentNullException>("program", () => Create(factory, null!, Types));
        Assert.Throws<ArgumentNullException>("types", () => Create(factory, ValidationTestData.Program(), null!));
    }

    private static IManagedStaticDataBuilder Create(BarebonesStaticDataBuilderFactory factory, ReachableProgram program, ManagedTypeLayouts types) =>
        factory.Create(EmissionFixtures.Snapshot, ValidationTestData.Types(), ValidationTestData.Fields(), StageFixtures.Silent<ITypeFinder>(),
            StageFixtures.Silent<ITypeDefinitionResolver>(), StageFixtures.Silent<ITypeIdentityResolver>(),
            StageFixtures.Silent<IMetadataIdentityBaseTypeResolver>(), program, types);
}
