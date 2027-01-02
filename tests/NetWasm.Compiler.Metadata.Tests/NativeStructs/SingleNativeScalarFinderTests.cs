// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class SingleNativeScalarFinderTests
{
    private static NativeStructField Item(CliTypeIdentity type, int offset = 0, int size = 4, NativeScalarForm? form = null, NativeStructLayout? nested = null) =>
        new(Field(type), type, offset, size, form, nested);

    private static CliTypeIdentity? Find(int size, params NativeStructField[] fields) =>
        new SingleNativeScalarFinder().Find(Layout(size, 4, false, fields));

    [Fact]
    public void OneFieldThatFillsTheStructIsItsScalar()
    {
        var pointer = CliTypeIdentity.UnmanagedPointer(I4);
        var function = CliTypeIdentity.FunctionPointer(new(0, 0, 0, new(I4, [])));
        var form = NativeScalarMarshalling.Form(Bool, null, default)!;

        Assert.Equal(I4, Find(4, Item(I4)));
        Assert.Equal(pointer, Find(4, Item(pointer)));
        Assert.Equal(function, Find(4, Item(function)));
        Assert.Equal(form.Native, Find(4, Item(Bool, form: form)));
        Assert.Equal(Utf16, Find(4, Item(Struct("Inner"), nested: Layout(4, 4) with { Scalar = Utf16 })));
        Assert.Equal(CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.FromStackKind(CliValueKind.Void)),
            Find(4, Item(Class("Handler")) with { Reference = new(NativeReferenceKind.Delegate) }));
        Assert.Null(Find(4, Item(Struct("Inner"))));
        Assert.Null(Find(8, Item(I4), Item(I4, 4)));
        Assert.Null(Find(8, Item(I4, 4)));
        Assert.Null(Find(8, Item(I4)));
        Assert.Null(Find(0));
    }

    [Fact]
    public void ALayoutIsRequired() => Assert.Throws<ArgumentNullException>("layout", () => new SingleNativeScalarFinder().Find(null!));
}
