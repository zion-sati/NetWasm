// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedTypeEncoderTests
{
    private static readonly EntityKey FirstField = new(App, 0x04000001), SecondField = new(App, 0x04000002);
    private static readonly AddedType First = Added(0x02000005, "First", false, 40, FirstField), Second = Added(0x02000006, "Second", true, 41, SecondField);
    private static readonly CliTypeIdentity Number = CliTypeIdentity.Primitive("System.Int32", CliValueKind.I4, true);

    // The answers of a later compile, read from what the ledger keeps, are those of this one.
    [Fact]
    public void TheLedgerKeepsHowTheTypesLie()
    {
        var value = new ValueLayout(Second.Identity, 8, 8, [0]);
        var types = new AppendedTypeEncoder().Encode(new([First, Second], [(FirstField, new(8) { Type = Number }), (SecondField, new(0) { Type = Number })], [value]));

        Assert.Equal([("Some", "First", false, 40), ("Some", "Second", true, 41)], types.Select(static type => (type.Namespace, type.Name, type.IsValueType, type.TypeId)));
        Assert.Equal([First.Definition.Key, Second.Definition.Key], types.Select(static type => type.Definition));
        Assert.Equal([6, 5], types.Select(static type => type.Layouts.Length));
        var last = Last().With(new(types.SelectMany(static type => type.Layouts).ToDictionary(static layout => (layout.Kind, layout.Key), static layout => new ReadOnlyMemory<byte>(layout.Answer))));
        foreach (var type in new[] { First, Second })
        {
            Assert.Equal(24, last.Get<ObjectLayout>(UnitQueryKind.ObjectLayout, type.Identity.CanonicalName).Size);
            Assert.Equal(type.Layout.TypeId.Value, last.Get<ObjectLayout>(UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKeys.Of(type.Definition.Key)).TypeId.Value);
            var found = last.Get<UnitLookup<ObjectLayout>>(UnitQueryKind.ObjectLayoutLookup, type.Identity.CanonicalName);
            Assert.Equal((true, 24), (found.Found, found.Value.Size));
            Assert.False(last.Get<bool>(UnitQueryKind.Finalizable, type.Identity.CanonicalName));
        }
        Assert.Equal(8, last.Get<FieldLayout>(UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKeys.Of(FirstField)).Offset);
        Assert.Equal(0, last.Get<FieldLayout>(UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKeys.Of(SecondField)).Offset);
        Assert.Equal([0], last.Get<ValueLayout>(UnitQueryKind.ValueLayout, Second.Identity.CanonicalName).ReferenceOffsets);
        Assert.Throws<ArgumentNullException>("layouts", () => new AppendedTypeEncoder().Encode(null!));
    }

    private static AddedType Added(int token, string name, bool isValueType, int number, EntityKey field) => new(
        new(new(App, token), "Some", name, isValueType, [field], []), CliTypeIdentity.Named(App, "Some", name, isValueType), 3, new(number, 24, [8]));
}
