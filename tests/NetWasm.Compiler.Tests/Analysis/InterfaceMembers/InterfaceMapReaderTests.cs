// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.InterfaceMembers.InterfaceMemberFixtures;

namespace NetWasm.Compiler.Tests.Analysis.InterfaceMembers;

public sealed class InterfaceMapReaderTests
{
    private static readonly CliTypeIdentity Type = Named("Type");
    private static readonly CliTypeIdentity BaseType = Named("Base");
    private static readonly CliTypeIdentity A = Named("A");
    private static readonly CliTypeIdentity B = Named("B");
    private static readonly CliTypeIdentity C = Named("C");

    [Fact]
    public void TheBaseTypesInterfacesComeFirstAndEachComesOnceBeforeThoseItDerivesFrom()
    {
        var interfaces = new Interfaces((BaseType, [B]), (Type, [A, C, B]), (A, [C]));
        var reader = new InterfaceMapReader(interfaces, new Bases((Type, BaseType)));

        Assert.Equal([B, A, C], reader.Read(Type));
        Assert.Equal([B], reader.Read(BaseType));
    }

    [Fact]
    public void ATypeWithoutInterfacesHasAnEmptyMap() =>
        Assert.Empty(new InterfaceMapReader(new Interfaces(), new Bases()).Read(Type));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnArrayHasItsBaseTypesInterfacesOnly(bool isVector)
    {
        var array = isVector ? CliTypeIdentity.SzArray(Int) : CliTypeIdentity.Array(Int, 2);
        var reader = new InterfaceMapReader(new Interfaces((array, [A]), (BaseType, [B])), new Bases((array, BaseType)));

        Assert.Equal([B], reader.Read(array));
    }

    [Fact]
    public void ReadsATypeOnce()
    {
        var interfaces = new Interfaces((Type, [A]));
        var reader = new InterfaceMapReader(interfaces, new Bases());

        reader.Read(Type);
        reader.Read(Type);

        Assert.Equal([Type, A], interfaces.Asked);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new InterfaceMapReader(null!, new Bases()));
        Assert.Throws<ArgumentNullException>(() => new InterfaceMapReader(new Interfaces(), null!));
    }
}
