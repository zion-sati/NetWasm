// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeArrayFieldPlannerTests
{
    private readonly NativeStructSource _structs = new();

    private static NativeArrayFieldPlanner Planner() => new(new NativeStructSource());

    private static NativeFieldDeclaration Array(CliTypeIdentity element, UnmanagedType? subtype = null, bool unicode = false,
        UnmanagedType? marshalAs = UnmanagedType.ByValArray, int? count = 3) =>
        Declared(CliTypeIdentity.SzArray(element), marshalAs, unicode, count, subtype);

    [Theory]
    [InlineData("bool", null, false, nameof(NativeReferenceKind.ArrayBoolean), 4)]
    [InlineData("bool", UnmanagedType.Bool, false, nameof(NativeReferenceKind.ArrayBoolean), 4)]
    [InlineData("bool", UnmanagedType.U1, false, nameof(NativeReferenceKind.ArrayBoolean), 1)]
    [InlineData("bool", UnmanagedType.I1, false, nameof(NativeReferenceKind.ArrayBoolean), 1)]
    [InlineData("bool", UnmanagedType.I4, false, null, 0)]
    [InlineData("char", UnmanagedType.U2, false, nameof(NativeReferenceKind.ArrayCopy), 2)]
    [InlineData("char", UnmanagedType.I2, false, nameof(NativeReferenceKind.ArrayCopy), 2)]
    [InlineData("char", null, true, nameof(NativeReferenceKind.ArrayCopy), 2)]
    [InlineData("char", null, false, nameof(NativeReferenceKind.ArrayAnsi), 1)]
    [InlineData("char", UnmanagedType.U1, true, nameof(NativeReferenceKind.ArrayAnsi), 1)]
    [InlineData("char", UnmanagedType.I1, true, nameof(NativeReferenceKind.ArrayAnsi), 1)]
    [InlineData("char", UnmanagedType.I4, true, null, 0)]
    [InlineData("i8", null, false, nameof(NativeReferenceKind.ArrayCopy), 8)]
    [InlineData("i8", UnmanagedType.I8, false, null, 0)]
    [InlineData("string", null, false, null, 0)]
    public void APrimitivesElementsFollowTheirSubtype(string element, UnmanagedType? subtype, bool unicode, string? kind, int size)
    {
        var planned = Reference(Planner().Plan(Array(CliTypeIdentity.Primitive(element, CliValueKind.I4), subtype, unicode), Pass(),
            new FixedTypePlanner(null)));

        Assert.Equal(kind, planned?.Kind.ToString());
        Assert.Equal((size, 3 * size, size), (planned?.ElementSize ?? 0, planned?.Size ?? 0, planned?.Alignment ?? 0));
    }

    // Only an array with no [MarshalAs] at all is one desktop .NET rejects.
    [Theory]
    [InlineData(null, 3, true)]
    [InlineData(UnmanagedType.LPArray, 3, false)]
    [InlineData(UnmanagedType.ByValArray, null, false)]
    public void AnArrayThatIsNotInlineIsNotConverted(UnmanagedType? marshalAs, int? count, bool rejected)
    {
        var pass = Pass();

        Assert.Null(Planner().Plan(Array(I4, marshalAs: marshalAs, count: count), pass, new FixedTypePlanner(null)));
        Assert.Equal(rejected, pass.Rejected);
    }

    [Theory]
    [InlineData("i2", 2)]
    [InlineData("string", 0)]
    public void AnEnumsElementsAreItsUnderlyingValues(string underlying, int size)
    {
        var shade = _structs.Add("Shade", []);
        _structs.Change(shade, definition => definition with { IsEnum = true, EnumUnderlyingType = CliTypeIdentity.Primitive(underlying, CliValueKind.I4) });

        var planned = Reference(new NativeArrayFieldPlanner(_structs).Plan(Array(shade), Pass(), new FixedTypePlanner(null)));

        Assert.Equal(size == 0 ? null : (NativeReferenceKind.ArrayEnum, 3, size, 3 * size, size), planned);
    }

    [Fact]
    public void AStructuresElementsHaveItsLayout()
    {
        var point = _structs.Add("Point", []);
        var planner = new NativeArrayFieldPlanner(_structs);

        Assert.Equal((NativeReferenceKind.ArrayStructure, 3, 12, 36, 4),
            Reference(planner.Plan(Array(point), Pass(), new FixedTypePlanner(Layout(12, 4)))));
        Assert.Null(planner.Plan(Array(point), Pass(), new FixedTypePlanner(null)));
        Assert.Null(planner.Plan(Array(point, UnmanagedType.Struct), Pass(), new FixedTypePlanner(Layout(12, 4))));
    }

    [Fact]
    public void AnElementThatCannotBeReadOrIsAClassIsNotConverted() =>
        Assert.All(new[] { Struct("Unknown"), Class("Thing"), CliTypeIdentity.SzArray(I4), CliTypeIdentity.UnmanagedPointer(I4) }, element =>
            Assert.Null(Planner().Plan(Array(element), Pass(), new FixedTypePlanner(Layout(4, 4)))));

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var types = new FixedTypePlanner(null);
        Assert.Throws<ArgumentNullException>("field", () => Planner().Plan(null!, Pass(), types));
        Assert.Throws<ArgumentNullException>("pass", () => Planner().Plan(Declared(I4), null!, types));
        Assert.Throws<ArgumentNullException>("types", () => Planner().Plan(Declared(I4), Pass(), null!));
    }
}
