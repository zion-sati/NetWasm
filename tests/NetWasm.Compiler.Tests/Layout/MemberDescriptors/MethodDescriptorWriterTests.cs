// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class MethodDescriptorWriterTests
{
    private readonly DescriptorShapes.Owners _owners = new();
    private readonly DescriptorShapes.Fields _fields = new();
    private readonly DescriptorShapes.Names _names = new();
    private readonly ManagedStaticDataBuildState _state = new();

    [Theory]
    [InlineData(".ctor")]
    [InlineData(".cctor")]
    public void AConstructorHasNoReturnTypeOrProperty(string name)
    {
        var method = Method(name);

        var bytes = Write(method, null);

        Assert.Equal([77, 0, 0, 0, 0, 0, 0, 0], bytes);
        Assert.Equal([DescriptorShapes.Owner], _owners.Written);
        Assert.Equal([(method.CanonicalName, name)], _names.Written);
        Assert.Equal(Common, _fields.Written);
    }

    [Fact]
    public void AMethodNamesItsReturnType()
    {
        Write(Method("Run"), null);

        Assert.Equal([.. Common, ("ReturnTypeId", DescriptorValue.Number(2))], _fields.Written);
    }

    [Fact]
    public void AnAccessorNamesItsProperty()
    {
        var getter = Method("get_Value");
        var property = DescriptorShapes.Property("Value", getter, null);
        _state.PropertyDescriptors.Add(property.CanonicalName, 256);

        Write(getter, property);

        Assert.Equal(
            [.. Common, ("ReturnTypeId", DescriptorValue.Number(2)), ("Property", DescriptorValue.Address(256))],
            _fields.Written);
    }

    [Fact]
    public void AnAccessorOfAPropertyWithoutStorageFails()
    {
        var getter = Method("get_Value");
        var property = DescriptorShapes.Property("Value", getter, null);

        Assert.Equal(
            $"property descriptor '{property.CanonicalName}' was not assigned static storage",
            DescriptorShapes.Fails(() => Write(getter, property)));
    }

    private static (string, DescriptorValue)[] Common =>
    [
        ("Flags", DescriptorValue.Number((int)RuntimeMemberDescriptorFlags.Public)),
        ("ParameterTypeIds", DescriptorValue.Address(512)),
        ("ParameterCount", DescriptorValue.Number(2)),
    ];

    private static MethodInstanceModel Method(string name) => DescriptorShapes.Method(name) with
    {
        Signature = new MethodSignatureModel(DescriptorShapes.Integer, [DescriptorShapes.Integer, DescriptorShapes.Owner]),
    };

    private byte[] Write(MethodInstanceModel method, PropertyInstanceModel? property) =>
        new MethodDescriptorWriter(_owners, new Flags(), _fields, _names, new DescriptorShapes.TypeIds(), _state)
            .Write(DescriptorShapes.Reserved(method), 512, property);

    private sealed class Flags : IMethodDescriptorFlagReader
    {
        public RuntimeMemberDescriptorFlags Read(MethodInstanceModel method) => RuntimeMemberDescriptorFlags.Public;
    }
}
