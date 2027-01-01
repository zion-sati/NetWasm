// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Layout;

// The shared array table lists an array or interface type as a target only where its element is a reference with a
// type id: an array of pointers holds no references, and an element the layouts give no id (an array type nothing
// constructed, a named type without a layout) has no object a shared array could hold, so its target is left out.
public sealed class SharedArrayTargetDataBuilderTests
{
    private static readonly AssemblyIdentity Assembly = new("shared-array-targets");

    [Fact]
    public void OnlyATargetWhoseElementIsAReferenceWithATypeIdIsListed()
    {
        var shared = CliTypeIdentity.SzArray(CliTypeIdentity.Named(Assembly, "System", "SharedArrayElement", false));
        var leaf = CliTypeIdentity.Named(Assembly, "Fixture", "Leaf", false);
        var stray = CliTypeIdentity.Named(Assembly, "Fixture", "Stray", false);
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var constructed = new Dictionary<CliTypeIdentity, ObjectLayout>
        {
            [shared] = Layout(10),
            [CliTypeIdentity.SzArray(leaf)] = Layout(50),
            // Its element, Twig[], has no layout of its own.
            [CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(CliTypeIdentity.Named(Assembly, "Fixture", "Twig", false)))] = Layout(60),
            [CliTypeIdentity.SzArray(stray)] = Layout(70),
            [CliTypeIdentity.SzArray(CliTypeIdentity.UnmanagedPointer(integer))] = Layout(80),
        };
        var program = ValidationTestData.Program() with { SharedArrays = new([shared], ValidationTestData.Instance()) };
        var target = WasmTargetLayout.For(WasmTarget.Wasm32);
        var types = new ManagedTypeLayouts(ImmutableDictionary<EntityKey, ObjectLayout>.Empty.Add(Key(leaf), Layout(5)), [], [],
            constructed.ToImmutableDictionary(), new(), target, 0, 0, 0, 0);
        var state = new ManagedStaticDataBuildState();

        new SharedArrayTargetDataBuilder(program, new Definitions(), types, target, state, new StaticDataAllocator(state.Space), new SharedArrayTargetReader(new ArrayInterfaceClassifier())).Build();

        var data = Assert.Single(state.Segments).Data;
        int[] words = [.. Enumerable.Range(0, data.Length / sizeof(int)).Select(index =>
            BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan()[(index * sizeof(int))..]))];
        // The shared vector's id, no other shape, and Leaf[] alone: its element Leaf has id 5.
        Assert.Equal([10, 0, 0, 0, 50, 10, 5], words);
        Assert.Equal(1, state.SharedArrayTargetCount);
        Assert.Throws<ArgumentNullException>("targets", () => new SharedArrayTargetDataBuilder(program, new Definitions(), types, target, state, new StaticDataAllocator(state.Space), null!));
    }

    private static ObjectLayout Layout(int typeId) => new(typeId, 8, []);

    private static EntityKey Key(CliTypeIdentity type) => new(Assembly, type.FullName == "Fixture.Leaf" ? 0x02000001 : 0x02000002);

    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(Key(identity), "Fixture", identity.FullName ?? "", false, [], []);
    }
}
