// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class AccessorPropertyIndexerTests
{
    private static readonly MethodInstanceModel Getter = DescriptorShapes.Method("get_Value", 0x06000001);
    private static readonly MethodInstanceModel Setter = DescriptorShapes.Method("set_Value", 0x06000002);

    [Fact]
    public void EachAccessorHasItsProperty()
    {
        var both = DescriptorShapes.Property("Value", Getter, Setter);

        var index = new AccessorPropertyIndexer().Index([both, DescriptorShapes.Property("None", null, null)]);

        Assert.Equal(2, index.Count);
        Assert.Same(both, index[Getter.CanonicalName]);
        Assert.Same(both, index[Setter.CanonicalName]);
    }

    [Fact]
    public void AnAccessorOfTwoPropertiesFails() =>
        Assert.Equal(
            $"method descriptor '{Getter.CanonicalName}' is associated with multiple property accessors",
            DescriptorShapes.Fails(() => new AccessorPropertyIndexer().Index(
                [DescriptorShapes.Property("One", Getter, null), DescriptorShapes.Property("Two", null, Getter)])));

    [Fact]
    public void PropertiesAreRequired() => Assert.Throws<ArgumentNullException>(() => new AccessorPropertyIndexer().Index(null!));
}
