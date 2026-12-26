// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Layout;

public sealed class StringDataBuilderTests
{
    private static readonly TypeDefinitionModel String = new(new(new("Core"), 0x02000001), "System", "String", false, [], []);

    // String's table of interned strings walks a program's own literals, and in one that takes a running program's place, the
    // literals that one started with.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLiteralsToWalkAreTheOnesTheProgramStartedWith(bool running)
    {
        var state = new ManagedStaticDataBuildState { KeptStringLiterals = running ? new(4096, 24) : null };
        var target = WasmTargetLayout.For(WasmTarget.Wasm32);
        var types = new ManagedTypeLayouts(ImmutableDictionary<EntityKey, ObjectLayout>.Empty.Add(String.Key, new(1, 12, [])), [], [], [], new(), target, -1, -1, -1, -1);

        new StringDataBuilder(EmissionFixtures.Fake<ITypeFinder>((_, _) => String), ValidationTestData.Program() with { StringLiterals = ["a", "bc"] },
            types, target, state, new StaticDataAllocator(state.Space), new StringObjectEncoder()).Build();

        var (first, last) = (state.Strings["a"], state.Strings["bc"]);
        Assert.Equal(running ? (4096, 4120) : (first.Address.Value, last.Address.Value + state.Segments[1].Data.Length), (state.StringLiteralsStart, state.StringLiteralsEnd));
    }
}
