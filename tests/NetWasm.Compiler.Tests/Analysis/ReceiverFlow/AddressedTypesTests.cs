// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class AddressedTypesTests
{
    private static readonly CliTypeIdentity Frame = CliTypeIdentity.Named(new("Flow"), "Fixtures", "Frame", true);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4, isValueType: true);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);

    [Fact]
    public void DataIsANumberOrPointerAndAStructIsANamedValueType()
    {
        Assert.True(AddressedTypes.IsData(Byte));
        Assert.True(AddressedTypes.IsData(CliTypeIdentity.UnmanagedPointer(Byte)));
        Assert.False(AddressedTypes.IsData(Frame));
        Assert.False(AddressedTypes.IsData(Object));
        Assert.False(AddressedTypes.IsData(null));
        Assert.True(AddressedTypes.IsStruct(Frame));
        Assert.False(AddressedTypes.IsStruct(Byte));
        Assert.False(AddressedTypes.IsStruct(CliTypeIdentity.GenericParameter(method: true, 0)));
        Assert.False(AddressedTypes.IsStruct(null));
    }
}
