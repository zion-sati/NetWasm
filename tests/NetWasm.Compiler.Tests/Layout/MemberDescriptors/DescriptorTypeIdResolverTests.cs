// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class DescriptorTypeIdResolverTests
{
    private static readonly ObjectLayout Constructed = new(11, 8, []);
    private static readonly ObjectLayout Named = new(12, 8, []);

    [Fact]
    public void AConstructedTypesLayoutComesFirst()
    {
        var types = DescriptorShapes.Layouts() with
        {
            ConstructedObjects = ImmutableDictionary<CliTypeIdentity, ObjectLayout>.Empty.Add(DescriptorShapes.Owner, Constructed),
            ObjectIdentities = ImmutableDictionary<CliTypeIdentity, ObjectLayout>.Empty
                .Add(DescriptorShapes.Owner, Named)
                .Add(DescriptorShapes.Integer, Named),
        };

        Assert.Equal(11, new DescriptorTypeIdResolver(types).Resolve(DescriptorShapes.Owner));
        Assert.Equal(12, new DescriptorTypeIdResolver(types).Resolve(DescriptorShapes.Integer));
    }

    [Fact]
    public void ATypeWithoutALayoutFails() =>
        Assert.Equal(
            $"object layout for descriptor type '{DescriptorShapes.Owner.CanonicalName}' was not generated",
            DescriptorShapes.Fails(() => new DescriptorTypeIdResolver(DescriptorShapes.Layouts()).Resolve(DescriptorShapes.Owner)));

    [Fact]
    public void ATypeIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => new DescriptorTypeIdResolver(DescriptorShapes.Layouts()).Resolve(null!));
}
