// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class DescriptorFieldOffsetResolverTests
{
    private static readonly EntityKey First = DescriptorShapes.Key(0x04000001);
    private static readonly EntityKey Second = DescriptorShapes.Key(0x04000002);

    private readonly ManagedTypeLayouts _layouts = DescriptorShapes.Layouts();

    [Fact]
    public void AFieldIsFoundByName()
    {
        _layouts.ValueLayoutState.Fields.Add(Second, new FieldLayout(24));

        Assert.Equal(24, Resolve("Flags", (First, "Name"), (Second, "Flags")));
    }

    [Fact]
    public void ATypeWithoutTheFieldFails() =>
        Assert.Contains("must define exactly one 'Flags' field", DescriptorShapes.Fails(() => Resolve("Flags", (First, "Name"))));

    [Fact]
    public void ATypeWithTwoSuchFieldsFails() =>
        Assert.Contains(
            "must define exactly one 'Flags' field",
            DescriptorShapes.Fails(() => Resolve("Flags", (First, "Flags"), (Second, "Flags"))));

    [Fact]
    public void AFieldWithoutALayoutFails() =>
        Assert.Contains("was not generated", DescriptorShapes.Fails(() => Resolve("Flags", (First, "Flags"))));

    [Fact]
    public void ADescriptorTypeIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => new DescriptorFieldOffsetResolver(new Repository([]), _layouts).Resolve(null!, "Flags"));

    private int Resolve(string name, params (EntityKey Key, string Name)[] fields) =>
        new DescriptorFieldOffsetResolver(new Repository(fields), _layouts).Resolve(
            DescriptorShapes.DescriptorType with { Fields = [.. fields.Select(static field => field.Key)] },
            name);

    private sealed class Repository((EntityKey Key, string Name)[] fields) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => new(
            key,
            DescriptorShapes.DescriptorType.Key,
            fields.Single(field => field.Key == key).Name,
            DescriptorShapes.Integer,
            isStatic: false);
    }
}
