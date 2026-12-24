// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class ByRefLikeCheckerTests
{
    private readonly Definitions _definitions = new("Span");

    [Theory]
    [InlineData("Span", true)]
    [InlineData("Int", false)]
    public void TellsARefStructFromOtherStructs(string name, bool byRefLike) =>
        Assert.Equal(byRefLike, new ByRefLikeChecker(_definitions).Check(Struct(name)));

    [Fact]
    public void TellsAGenericRefStruct() => Assert.True(new ByRefLikeChecker(_definitions)
        .Check(CliTypeIdentity.GenericInstantiation(Struct("Span"), [Integer])));

    // Neither a class nor a reference to a struct is resolved.
    [Fact]
    public void ResolvesOnlyStructTypes()
    {
        var checker = new ByRefLikeChecker(_definitions);

        Assert.False(checker.Check(Class("Span")));
        Assert.False(checker.Check(CliTypeIdentity.ManagedByReference(Struct("Span"))));
        Assert.False(checker.Check(Integer));
        Assert.Equal(0, _definitions.Resolved);
    }

    [Fact]
    public void RequiresItsCollaborators() => Assert.Throws<ArgumentNullException>(() => new ByRefLikeChecker(null!));

    private sealed class Definitions(string refStruct) : ITypeDefinitionResolver
    {
        public int Resolved { get; private set; }

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            Resolved++;
            var name = (identity.ElementType ?? identity).FullName!;
            return new(Key(0x02000020), "Sample", name, true, [], []) { IsByRefLike = name.EndsWith(refStruct, StringComparison.Ordinal) };
        }
    }
}
