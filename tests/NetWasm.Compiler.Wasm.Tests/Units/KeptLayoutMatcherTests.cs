// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class KeptLayoutMatcherTests
{
    private static readonly CliTypeIdentity Mode = CliTypeIdentity.Named(new AssemblyIdentity("Library"), "Library", "Mode", isValueType: true);

    // The enum as its own assembly names it, and as another does.
    private static readonly CliTypeIdentity Stored = Mode.WithStackStorageType(CliTypeIdentity.FromStackKind(CliValueKind.I4));

    public static TheoryData<object, object, object, bool> Layouts => new()
    {
        { UnitQueryKind.InstanceField, new FieldLayout(4) { Type = Mode }, new FieldLayout(4) { Type = Mode }, true },
        { UnitQueryKind.InstanceField, new FieldLayout(4) { Type = Mode }, new FieldLayout(4) { Type = Stored }, true },
        { UnitQueryKind.InstanceField, new FieldLayout(4) { Type = Mode }, new FieldLayout(8) { Type = Stored }, false },
        { UnitQueryKind.InstanceFieldOfDefinition, new FieldLayout(4) { Type = Mode }, new FieldLayout(4) { Type = Stored, Size = 8 }, false },
        { UnitQueryKind.InstanceFieldOfDefinition, new FieldLayout(4) { Type = Mode }, new FieldLayout(4) { Type = CliTypeIdentity.FromStackKind(CliValueKind.I4) }, false },
        { UnitQueryKind.ValueLayout, new ValueLayout(Mode, 4, 4, []), new ValueLayout(Stored, 4, 4, []), true },
        { UnitQueryKind.ValueLayout, new ValueLayout(Mode, 4, 4, []), new ValueLayout(Stored, 8, 4, []), false },
        { UnitQueryKind.ValueLayout, new ValueLayout(Pair(Mode), 8, 4, []), new ValueLayout(Pair(Stored), 8, 4, []), true },
        { UnitQueryKind.InstanceField, new FieldLayout(4) { Type = CliTypeIdentity.SzArray(Pair(Mode)) }, new FieldLayout(4) { Type = CliTypeIdentity.SzArray(Pair(Stored)) }, true },
        { UnitQueryKind.InstanceField, new FieldLayout(4) { Type = Pair(Pair(Mode)) }, new FieldLayout(4) { Type = Pair(Pair(Stored)) }, true },
        { UnitQueryKind.InstanceField, new FieldLayout(4) { Type = Pair(Pair(Mode)) }, new FieldLayout(4) { Type = Pair(Mode) }, false },
        { UnitQueryKind.ObjectLayout, new ObjectLayout(5, 16, [4]), new ObjectLayout(5, 16, [4]), true },
        { UnitQueryKind.ObjectLayout, new ObjectLayout(5, 16, [4]), new ObjectLayout(5, 16, [8]), false },
        // Another type's number is another type to the running program.
        { UnitQueryKind.ObjectLayoutOfDefinition, new ObjectLayout(5, 16, [4]), new ObjectLayout(6, 16, [4]), false },
    };

    [Theory]
    [MemberData(nameof(Layouts))]
    public void LayoutsMatchWhereTheyLayObjectsOutAlike(object about, object first, object second, bool alike)
    {
        var kind = (UnitQueryKind)about;
        Assert.Equal(alike, new KeptLayoutMatcher().Match(kind, Kept(kind, first), Kept(kind, second)));
        Assert.Equal(alike, new KeptLayoutMatcher().Match(kind, Kept(kind, second), Kept(kind, first)));
    }

    // Loads extend the sign of one and not of the other, though name, size and offset are the same.
    [Fact]
    public void AnEnumStoredInAnotherWayDoesNotMatch()
    {
        var (unsigned, signed) = (Mode.WithStackStorageType(CliTypeIdentity.Primitive("u1", CliValueKind.I4)), Mode.WithStackStorageType(CliTypeIdentity.Primitive("i1", CliValueKind.I4)));
        foreach (var of in new Func<CliTypeIdentity, CliTypeIdentity>[] { static type => type, CliTypeIdentity.SzArray, Pair, static type => CliTypeIdentity.SzArray(Pair(type)) })
        {
            Assert.False(Matches(of(unsigned), of(signed)));
            Assert.True(Matches(of(unsigned), of(Mode)));
        }
    }

    [Fact]
    public void AClassDoesNotMatchTheStructItBecame() =>
        Assert.False(Matches(CliTypeIdentity.SzArray(Named(isValueType: false)), CliTypeIdentity.SzArray(Named(isValueType: true))));

    [Fact]
    public void AnAnswerAboutSomethingElseIsRefused() => Assert.Throws<ArgumentOutOfRangeException>("kind", () => new KeptLayoutMatcher().Match(
        UnitQueryKind.StringLayout, Kept(UnitQueryKind.StringLayout, new StringLayout(1, 2, 3)), Kept(UnitQueryKind.StringLayout, new StringLayout(1, 2, 4))));

    [Fact]
    public void ALayoutNamesNoMember()
    {
        var key = new EntityKey(new AssemblyIdentity("Library"), 0x06000001);
        Assert.Contains("Library", Assert.Throws<InvalidOperationException>(() => new NoMethods().GetMethod(key)).Message, StringComparison.Ordinal);
        Assert.Contains("Library", Assert.Throws<InvalidOperationException>(() => new NoFields().GetField(key)).Message, StringComparison.Ordinal);
    }

    private static bool Matches(CliTypeIdentity first, CliTypeIdentity second) => new KeptLayoutMatcher().Match(UnitQueryKind.InstanceField,
        Kept(UnitQueryKind.InstanceField, new FieldLayout(4) { Type = first }), Kept(UnitQueryKind.InstanceField, new FieldLayout(4) { Type = second }));

    private static CliTypeIdentity Named(bool isValueType) => CliTypeIdentity.Named(new AssemblyIdentity("Library"), "Library", "Shape", isValueType);

    private static CliTypeIdentity Pair(CliTypeIdentity of) => CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(new AssemblyIdentity("Library"), "Library", "Pair`1", isValueType: true), [of]);

    private static ReadOnlyMemory<byte> Kept(UnitQueryKind kind, object layout) => UnitAnswerCodec.Encode(kind, "", layout)!.Value.Head;
}
