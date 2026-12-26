// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

public sealed class FollowedTypeReaderTests
{
    [Fact]
    public void FollowsBoolsAndEnumsOf32BitsOrFewer()
    {
        var reader = new FollowedTypeReader(new Definitions(), followsReferences: false);
        Assert.Equal(FollowedType.Word, reader.Read(Kind));
        Assert.Equal(FollowedType.Word, reader.Read(Kind));
        Assert.Equal(FollowedType.Narrow, reader.Read(Small));
        Assert.Equal(FollowedType.Narrow, reader.Read(Bool));
        Assert.Equal(FollowedType.No, reader.Read(Int));
        Assert.Equal(FollowedType.No, reader.Read(null));
        Assert.Equal(FollowedType.No, reader.Read(CliTypeIdentity.ManagedByReference(Kind)));
        // A struct, whose definition is no enum, and one over 64 bits.
        Assert.Equal(FollowedType.No, reader.Read(CliTypeIdentity.Named(new("Values"), "Test", "Pair", true)));
        Assert.Equal(FollowedType.No, new FollowedTypeReader(new Wide(), false).Read(Kind));
        Assert.Throws<ArgumentNullException>("typeDefinitions", () => new FollowedTypeReader(null!, false));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FollowsReferencesWhereAskedFor(bool follows)
    {
        var reader = new FollowedTypeReader(new Definitions(), follows);
        Assert.Equal(follows ? FollowedType.Reference : FollowedType.No, reader.Read(Node));
        Assert.Equal(follows ? FollowedType.Reference : FollowedType.No, reader.Read(CliTypeIdentity.SzArray(Kind)));
    }

    private sealed class Wide : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => new(new(new("Values"), 0x02000009), "Test", "Wide", true, [], [])
        {
            IsEnum = true,
            EnumUnderlyingType = CliTypeIdentity.Primitive("i8", CliValueKind.I8, isValueType: true),
        };
    }
}
