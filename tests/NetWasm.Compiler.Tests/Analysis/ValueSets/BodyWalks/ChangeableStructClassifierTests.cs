// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class ChangeableStructClassifierTests
{
    private static readonly AssemblyIdentity Core = new(CoreLibrary.Name);

    // The types whose Type.GetTypeCode is not Object can't change; IntPtr's and a vector's is.
    public static TheoryData<string, CliTypeIdentity, bool> Boxes => new()
    {
        { "a class", Node, false },
        { "int", Int, false },
        { "long", CliTypeIdentity.Primitive("i8", CliValueKind.I8, isValueType: true), false },
        { "float", CliTypeIdentity.Primitive("f4", CliValueKind.F4, isValueType: true), false },
        { "double", CliTypeIdentity.Primitive("f8", CliValueKind.F8, isValueType: true), false },
        { "an enum", Kind, false },
        { "decimal", CliTypeIdentity.Named(Core, "System", "Decimal", true), false },
        { "DateTime", CliTypeIdentity.Named(Core, "System", "DateTime", true), false },
        { "IntPtr", CliTypeIdentity.Primitive("native int", CliValueKind.NativeInt, isValueType: true), true },
        { "a vector", CliTypeIdentity.Named(Core, "System.Numerics", "Vector", true, CliValueKind.V128), true },
        { "TimeSpan", CliTypeIdentity.Named(Core, "System", "TimeSpan", true), true },
        { "the program's own", CliTypeIdentity.Named(new("Values"), "System", "Decimal", true), true },
    };

    [Theory]
    [MemberData(nameof(Boxes))]
    public void OnlyAStructWithoutATypeCodeOfItsOwnMayChange(string name, CliTypeIdentity type, bool expected)
    {
        Assert.NotEmpty(name);
        Assert.Equal(expected, new ChangeableStructClassifier().Classify(type));
    }

    [Fact]
    public void ATypeIsRequired() =>
        Assert.Throws<ArgumentNullException>("type", () => new ChangeableStructClassifier().Classify(null!));
}
