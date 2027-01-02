// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class AcceptedArgumentTypeFinderTests
{
    // The primitives by the number of their CorElementType, and for each the types it widens to: upstream's primitiveWidenTable.
    private static readonly (string Name, CliValueKind Kind, int Element, int Widens)[] s_primitives =
    [
        ("bool", CliValueKind.I4, 2, 0x0004), ("char", CliValueKind.I4, 3, 0x3F88), ("i1", CliValueKind.I4, 4, 0x3550),
        ("u1", CliValueKind.I4, 5, 0x3FE8), ("i2", CliValueKind.I4, 6, 0x3540), ("u2", CliValueKind.I4, 7, 0x3F88),
        ("i4", CliValueKind.I4, 8, 0x3500), ("u4", CliValueKind.I4, 9, 0x3E00), ("i8", CliValueKind.I8, 10, 0x3400),
        ("u8", CliValueKind.I8, 11, 0x3800), ("f4", CliValueKind.F4, 12, 0x3000), ("f8", CliValueKind.F8, 13, 0x2000),
    ];

    private static readonly CliTypeIdentity s_int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity s_byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity s_nativeInt = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);
    private static readonly CliTypeIdentity s_struct = Named("Pair");
    private static readonly CliTypeIdentity s_intEnum = Named("Plain");
    private static readonly CliTypeIdentity s_otherIntEnum = Named("Other");
    private static readonly CliTypeIdentity s_byteEnum = Named("Small");

    [Fact]
    public void AParameterTakesTheNumbersThatWidenToIt()
    {
        foreach (var target in s_primitives)
        {
            var widening = s_primitives.Where(source => (source.Widens & 1 << target.Element) != 0).Select(source => $"primitive:{source.Name}");

            var types = Finder([]).Find(CliTypeIdentity.Primitive(target.Name, target.Kind));

            Assert.Equal($"primitive:{target.Name}", types[0].Stored.CanonicalName);
            Assert.Equal(widening.Order(StringComparer.Ordinal), types.Select(type => type.Stored.CanonicalName).Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void ANativeIntegerAndAStructTakeOnlyTheirOwnType()
    {
        Assert.Equal(["primitive:nativeint: 40"], Shown(Finder(Enums()).Find(s_nativeInt)));
        Assert.Equal([$"{s_struct.CanonicalName}: 41"], Shown(Finder(Enums()).Find(s_struct)));
    }

    // An enum is stored as its number, for the parameter and for the box.
    [Fact]
    public void EnumsCountAsTheirNumbers()
    {
        string[] expected = ["primitive:i4: 8,50,51", "primitive:i1: 4", "primitive:u1: 5,52", "primitive:char: 3", "primitive:i2: 6", "primitive:u2: 7"];

        Assert.Equal(expected, Shown(Finder(Enums()).Find(s_int)));
        Assert.Equal(expected, Shown(Finder(Enums()).Find(s_otherIntEnum)));
    }

    // A type the program has no box of can't come, so it costs nothing: not even the parameter's own number, where an enum is.
    [Fact]
    public void TypesWithoutABoxAreLeftOut()
    {
        Assert.Equal(["primitive:i4: 8,50,51", "primitive:u1: 52"], Shown(Finder(Enums(), "i1", "u1", "char", "i2", "u2").Find(s_int)));
        Assert.Equal(["primitive:i4: 50,51"], Shown(Finder([.. Enums().Take(2)], "i1", "u1", "char", "i2", "u2", "i4").Find(s_intEnum)));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("typeLayouts", () => new AcceptedArgumentTypeFinder(null!, new Storages([])));
        Assert.Throws<ArgumentNullException>("enumStorages", () => new AcceptedArgumentTypeFinder(new TypeLayouts([]), null!));
    }

    private static AcceptedArgumentTypeFinder Finder(ImmutableArray<EnumStorage> enums, params string[] withoutBoxes) =>
        new(new TypeLayouts(withoutBoxes), new Storages(enums));

    private static ImmutableArray<EnumStorage> Enums() => [Storage(s_intEnum, s_int, 50), Storage(s_otherIntEnum, s_int, 51), Storage(s_byteEnum, s_byte, 52)];

    private static EnumStorage Storage(CliTypeIdentity type, CliTypeIdentity underlying, int id) =>
        new(Numbers.Type(id), type, underlying, new ValueLayout(underlying, 4, 4, []), 4);

    private static IEnumerable<string> Shown(ImmutableArray<AcceptedArgumentType> types) => types.Select(type =>
        $"{type.Stored.CanonicalName}: {string.Join(",", type.TypeIds.Select(id => id.Value).Distinct().Order())}");

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Test", name, isValueType: true);

    private sealed class Storages(ImmutableArray<EnumStorage> storages) : IEnumStorageResolver
    {
        public ImmutableArray<EnumStorage> Resolve() => storages;
    }

    private sealed class TypeLayouts(string[] withoutBoxes) : ITypeLayoutProvider
    {
        public ProgramNumber StringTypeId => throw new NotSupportedException();
        public ProgramNumber TypeTypeId => throw new NotSupportedException();

        public ObjectLayout GetObjectLayout(EntityKey type) => throw new NotSupportedException();

        public ObjectLayout GetObjectLayout(CliTypeIdentity type) => new(Number(type), 16, []);

        public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout)
        {
            layout = default;
            if (type.Equals(s_struct) || withoutBoxes.Any(name => type.CanonicalName == $"primitive:{name}")) return false;
            layout = GetObjectLayout(type);
            return true;
        }

        private static int Number(CliTypeIdentity type) =>
            type.Equals(s_nativeInt) ? 40 : type.Equals(s_struct) ? 41 : type.Equals(s_intEnum) ? 50 : type.Equals(s_otherIntEnum) ? 51 :
            s_primitives.Single(primitive => type.CanonicalName == $"primitive:{primitive.Name}").Element;
    }
}
