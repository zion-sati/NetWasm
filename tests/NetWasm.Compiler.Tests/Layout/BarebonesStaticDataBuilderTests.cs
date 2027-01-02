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
        var state = new ManagedStaticDataBuildState { Space = new(BarebonesMemory.StackSize + 1), StringLiteralsStart = 16, StringLiteralsEnd = 40 };
        state.PreinitializedInitializers.Add(initializer);

        var data = new BarebonesStaticDataBuilder(WasmTargetLayout.Wasm32, state, _capabilities.Of<IStaticFieldStorageBuilder>(),
            _capabilities.Of<IStringDataBuilder>(), _capabilities.Of<IPreinitializedStaticDataBuilder>()).Build();

        Assert.Equal([typeof(IStaticFieldStorageBuilder), typeof(IStringDataBuilder), typeof(IPreinitializedStaticDataBuilder)],
            _capabilities.Calls.Select(static call => call.Capability));
        Assert.Equal(BarebonesMemory.StackSize + 4, data.EndAddress);
        Assert.Equal([initializer], data.PreinitializedInitializers);
        Assert.Equal((16, 40), (data.StringLiteralsStart, data.StringLiteralsEnd));
        Assert.Empty(data.TypeDescriptors);
    }

    [Fact]
    public void ABarebonesProgramsDataFollowsItsStack()
    {
        var data = Create(ValidationTestData.Program(), Types).Build();

        Assert.Equal(BarebonesMemory.StackSize, data.EndAddress);
        Assert.Empty(data.Segments);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("program", () => Create(null!, Types));
        Assert.Throws<ArgumentNullException>("types", () => Create(ValidationTestData.Program(), null!));
    }

    private static IManagedStaticDataBuilder Create(ReachableProgram program, ManagedTypeLayouts types) =>
        new BarebonesStaticDataBuilderFactory().Create(EmissionFixtures.Snapshot, ValidationTestData.Types(), ValidationTestData.Fields(), StageFixtures.Silent<ITypeFinder>(),
            StageFixtures.Silent<ITypeDefinitionResolver>(), StageFixtures.Silent<ITypeIdentityResolver>(),
            StageFixtures.Silent<IMetadataIdentityBaseTypeResolver>(), program, types);
}
