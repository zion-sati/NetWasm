// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

public sealed class KnownConstantDomainTests
{
    private static readonly AssemblyIdentity Assembly = new("DomainFixture");

    private static CliTypeIdentity Enum(string name) => CliTypeIdentity.Named(Assembly, "Fixture", name, true);

    // Each enum by name: its underlying type, whether it is [Flags], and its members' raw values as metadata holds them.
    private sealed class Types : ITypeDefinitionResolver
    {
        internal List<string> Resolved { get; } = [];

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            Resolved.Add(identity.CanonicalName);
            var name = identity.CanonicalName[(identity.CanonicalName.LastIndexOf('.') + 1)..];
            var (underlying, flags, raw) = name switch
            {
                "Mode" => ("i4", false, new ulong[] { 0, 1, 2, 0xFFFFFFFF }),
                "Small" => ("i1", false, [0x7F, 0x80]),
                "Byte" => ("u1", false, [0x2C, 0xC8]),
                "Short" => ("i2", false, [0xFFFF]),
                "Word" => ("u2", false, [0xFFFF]),
                "Letter" => ("char", false, [0x41]),
                "Unsigned" => ("u4", false, [0x80000000]),
                "Wide" => ("i8", false, [1]),
                "Options" => ("i4", true, [0, 1, 2, 8, 6]),
                "NoNone" => ("i4", true, [4]),
                "Empty" => ("i4", false, []),
                "NoMembers" => ("i4", true, []),
                _ => ("i4", false, [0]),
            };
            var model = new TypeDefinitionModel(new(Assembly, 0x02000001), "Fixture", name, true, [], [])
            {
                IsEnum = name != "Point",
                EnumUnderlyingType = CliTypeIdentity.Primitive(underlying, underlying == "i8" ? CliValueKind.I8 : CliValueKind.I4),
                EnumMembers = [.. raw.Select(static (value, index) => new EnumMemberModel($"M{index}", value))],
                IsFlagsEnum = flags,
            };
            return model;
        }
    }

    private static bool[] Admitted(KnownConstantDomain domain, CliTypeIdentity type, params int[] values) =>
        [.. values.Select(value => domain.Admits(type, value))];

    // bool holds 0 and 1; an enum its members as ldarg pushes them, sign-extended for a signed underlying type and
    // zero-extended otherwise; a 64-bit enum, a struct, int and a reference type hold none.
    [Fact]
    public void ATypeAdmitsTheValuesItDefines()
    {
        var types = new Types();
        var domain = new KnownConstantDomain(types);
        var boolean = CliTypeIdentity.Primitive("bool", CliValueKind.I4);

        Assert.True(domain.Admits(boolean, 0));
        Assert.True(domain.Admits(boolean, 1));
        Assert.False(domain.Admits(boolean, 2));
        Assert.Equal([true, true, true, true, false], Admitted(domain, Enum("Mode"), 0, 1, 2, -1, 3));
        Assert.Equal([true, true, false, false], Admitted(domain, Enum("Small"), 127, -128, 128, 255));
        Assert.Equal([true, true, false, false], Admitted(domain, Enum("Byte"), 44, 200, 300, -56));
        Assert.True(domain.Admits(Enum("Short"), -1));
        Assert.False(domain.Admits(Enum("Short"), 0xFFFF));
        Assert.True(domain.Admits(Enum("Word"), 0xFFFF));
        Assert.False(domain.Admits(Enum("Word"), -1));
        Assert.True(domain.Admits(Enum("Letter"), 'A'));
        Assert.True(domain.Admits(Enum("Unsigned"), int.MinValue));
        Assert.False(domain.Admits(Enum("Wide"), 1));
        Assert.False(domain.Admits(Enum("Point"), 0));
        Assert.False(domain.Admits(CliTypeIdentity.Primitive("i4", CliValueKind.I4), 0));
        Assert.False(domain.Admits(CliTypeIdentity.Named(Assembly, "Fixture", "Text", false), 0));
        Assert.False(domain.Admits(CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false), 0));
    }

    // A [Flags] enum holds any OR of its members, 0 included, and nothing a member's bits only partly cover (4 of 6's)
    // or with a bit no member has; each type is resolved once.
    [Fact]
    public void AFlagsEnumAdmitsEveryUnionOfItsMembers()
    {
        var types = new Types();
        var domain = new KnownConstantDomain(types);

        Assert.Equal([true, true, true, true, true, true, true, false, false],
            Admitted(domain, Enum("Options"), 0, 1, 2, 3, 6, 9, 11, 4, 16));
        Assert.True(domain.Admits(Enum("NoNone"), 0));
        Assert.True(domain.Admits(Enum("NoNone"), 4));
        Assert.False(domain.Admits(Enum("NoNone"), 5));
        Assert.Equal(2, types.Resolved.Count);
    }

    // A type admits constants where it admits any value: bool, an enum with a member, and a [Flags] enum with none,
    // which admits 0; an enum with no member, a 64-bit enum and every other type admit none.
    [Fact]
    public void ATypeAdmitsConstantsWhereItAdmitsAnyValue()
    {
        var domain = new KnownConstantDomain(new Types());

        Assert.True(domain.Admits(CliTypeIdentity.Primitive("bool", CliValueKind.I4)));
        Assert.True(domain.Admits(Enum("Mode")));
        Assert.True(domain.Admits(Enum("NoMembers")));
        Assert.True(domain.Admits(Enum("NoMembers"), 0));
        Assert.False(domain.Admits(Enum("Empty")));
        Assert.False(domain.Admits(Enum("Wide")));
        Assert.False(domain.Admits(Enum("Point")));
        Assert.False(domain.Admits(CliTypeIdentity.Primitive("i4", CliValueKind.I4)));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new KnownConstantDomain(null!));
        Assert.Throws<ArgumentNullException>(() => new KnownConstantDomain(new Types()).Admits(null!, 0));
        Assert.Throws<ArgumentNullException>(() => new KnownConstantDomain(new Types()).Admits((CliTypeIdentity)null!));
    }
}
