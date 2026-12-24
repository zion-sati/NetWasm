// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class PropertyDescriptorWriterTests
{
    private static readonly MethodInstanceModel Getter = DescriptorShapes.Method("get_Value", 0x06000001);
    private static readonly MethodInstanceModel Setter = DescriptorShapes.Method("set_Value", 0x06000002);

    private readonly DescriptorShapes.Fields _fields = new();
    private readonly DescriptorShapes.Names _names = new();
    private readonly ManagedStaticDataBuildState _state = new();

    [Fact]
    public void APropertyNamesItsAccessors()
    {
        _state.MethodDescriptors.Add(Getter.CanonicalName, 100);
        _state.MethodDescriptors.Add(Setter.CanonicalName, 200);
        var property = DescriptorShapes.Property("Value", Getter, Setter);

        var bytes = Write(property);

        Assert.Equal([77, 0, 0, 0, 0, 0, 0, 0], bytes);
        Assert.Equal([(property.CanonicalName, "Value")], _names.Written);
        Assert.Equal(
            [.. Types, ("Getter", DescriptorValue.Address(100)), ("Setter", DescriptorValue.Address(200))],
            _fields.Written);
    }

    [Fact]
    public void AMissingAccessorIsLeftOut()
    {
        Write(DescriptorShapes.Property("Value", null, null));

        Assert.Equal(Types, _fields.Written);
    }

    [Fact]
    public void AnAccessorWithoutStorageFails() =>
        Assert.Equal(
            $"method descriptor '{Getter.CanonicalName}' was not assigned static storage",
            DescriptorShapes.Fails(() => Write(DescriptorShapes.Property("Value", Getter, null))));

    private static (string, DescriptorValue)[] Types =>
        [("DeclaringTypeId", DescriptorValue.Number(1)), ("PropertyTypeId", DescriptorValue.Number(2))];

    private byte[] Write(PropertyInstanceModel property) =>
        new PropertyDescriptorWriter(_fields, _names, new DescriptorShapes.TypeIds(), _state).Write(DescriptorShapes.Reserved(property));
}
