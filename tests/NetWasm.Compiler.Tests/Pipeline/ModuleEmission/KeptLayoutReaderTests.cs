// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class KeptLayoutReaderTests
{
    // Each layout answers the query that asks for it, as a compile's own provider would.
    [Fact]
    public void EveryLayoutIsKeptUnderItsQuery()
    {
        var type = new EntityKey(ValidationTestData.Assembly, 0x02000002);
        var layouts = new ManagedLayoutSnapshot(
            new(ImmutableDictionary<EntityKey, ObjectLayout>.Empty.Add(type, new(5, 12, [4])),
                ImmutableDictionary<CliTypeIdentity, ObjectLayout>.Empty.Add(CliTypeIdentity.Named(type.Assembly, "", "Unit", false), new(5, 12, [4])),
                [], [], new(), WasmTargetLayout.Wasm32, 0, 0, 0, 0),
            new(96, ImmutableDictionary<EntityKey, StaticFieldLayout>.Empty.Add(new(type.Assembly, 0x04000001), new(64)), [],
                ImmutableDictionary<string, StringLayout>.Empty.Add("text", new(72, 4, 80)), [], [], [], [], [], []));

        var kept = new KeptLayoutReader().Read(layouts);

        var answers = UnitAnswers.Over(UnitStore.Empty, ValidationTestData.Methods(), ValidationTestData.Fields(), kept);
        var types = layouts.TypeLayouts;
        Assert.All(types.Objects, type => Assert.Equal(type.Value.TypeId,
            answers.Get<ObjectLayout>(UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKeys.Of(type.Key)).TypeId));
        Assert.All(types.ObjectIdentities, type => Assert.Equal(type.Value.TypeId,
            answers.Get<ObjectLayout>(UnitQueryKind.ObjectLayout, type.Key.CanonicalName).TypeId));
        Assert.All(layouts.StaticData.Strings, text => Assert.Equal(text.Value, answers.Get<StringLayout>(UnitQueryKind.StringLayout, text.Key)));
        Assert.All(layouts.StaticData.StaticFields, field => Assert.Equal(field.Value,
            answers.Get<StaticFieldLayout>(UnitQueryKind.StaticFieldOfDefinition, UnitQueryKeys.Of(field.Key))));
    }

    [Fact]
    public void NeedsLayouts() => Assert.Throws<ArgumentNullException>("layouts", () => new KeptLayoutReader().Read(null!));
}
