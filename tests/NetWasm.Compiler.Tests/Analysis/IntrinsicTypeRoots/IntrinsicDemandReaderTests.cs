// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.IntrinsicTypeRoots;

public sealed class IntrinsicDemandReaderTests
{
    private readonly IntrinsicDemandReader _reader = new();

    // Each intrinsic's demand, by name, as the runtime calls it.
    [Theory]
    [InlineData("ArrayCreateInstance", "CreateArrays")]
    [InlineData("ArrayCreateRectangularInstance", "CreateRectangularArrays")]
    [InlineData("ArrayCreateBoundedInstance", "CreateBoundedArrays")]
    [InlineData("ArrayCreateSharedInstance", "CreateSharedArrays")]
    [InlineData("RunClassConstructor", "RunClassConstructors")]
    [InlineData("AllocateUninitializedObject", "AllocateUninitialized")]
    [InlineData("StructMarshallingData", "MarshalStructures")]
    [InlineData("StructMarshallingFieldNames", "MarshalStructures StructMarshallingFieldNames")]
    [InlineData("StructMarshallingConstruct", "StructMarshallingConstruct")]
    [InlineData("NullableGetUnderlyingType", "InspectNullable")]
    [InlineData("ArraySetValue", "InspectNullable")]
    [InlineData("EnumGetUnderlyingType", "EnumUnderlyingTypes")]
    [InlineData("EnumGetNames", "EnumNames")]
    [InlineData("EnumToObject", "BoxEnums")]
    [InlineData("ArrayGetValue", "BoxArrayElements")]
    [InlineData("EnumGetValues", "EnumValues TypeBasedEnumValues")]
    public void AnIntrinsicTurnsItsDemandOn(string intrinsic, string demands)
    {
        var read = _reader.Read(default, RootShapes.Method("Call"), Enum.Parse<RuntimeIntrinsic>(intrinsic));

        Assert.Equal(demands.Split(' '), On(read));
        // A demand stays on.
        Assert.Equal(read, _reader.Read(read, RootShapes.Method("Call"), null));
    }

    // Enum.GetValues<TEnum> names its enum, so it asks nothing of the other enums.
    [Fact]
    public void AGenericGetValuesIsNotTypeBased() => Assert.Equal(["EnumValues"],
        On(_reader.Read(default, RootShapes.Method("Call", RootShapes.Color), RuntimeIntrinsic.EnumGetValues)));

    [Theory]
    [InlineData(false, "MakeVectorTypes")]
    [InlineData(true, "MakeRankedTypes")]
    public void MakeArrayTypeIsReadFromTheMethod(bool ranked, string demand)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference, ranked ? [CliValueKind.I4] : []);
        var method = RootShapes.Method("MakeArrayType");
        method = method with
        {
            Definition = method.Definition with { Signature = signature },
            DeclaringType = CliTypeIdentity.Named(new("Roots"), "System", "Type", isValueType: false),
            Signature = signature,
        };

        var read = _reader.Read(default, method, null);

        Assert.Equal([demand], On(read));
        // A demand stays on.
        Assert.Equal(read, _reader.Read(read, method, null));
    }

    [Fact]
    public void AnyOtherMethodDemandsNothing()
    {
        Assert.Equal(default, _reader.Read(default, RootShapes.Method("Call"), null));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(default, null!, null));
    }

    private static string[] On(RuntimeIntrinsicDemands demands) =>
    [
        .. typeof(RuntimeIntrinsicDemands).GetProperties().Where(property => property.PropertyType == typeof(bool) &&
            (bool)property.GetValue(demands)!).Select(static property => property.Name),
    ];
}
