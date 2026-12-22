// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

// A copy covers a type when its length is sizeof the type, the size of a primitive or a vector, or the declared size of
// a struct without instance fields.
public sealed class CopyCoverageCheckerTests
{
    private static readonly EntityKey Owner = new(Assembly, 0x02000030);
    private static readonly FieldDefinitionModel StaticField = new(new(Assembly, 0x04000010), Owner, "Shared", CliValueKind.I4, true);
    private static readonly FieldDefinitionModel LiteralField = new(new(Assembly, 0x04000011), Owner, "Limit", CliValueKind.I4, false)
    {
        IsLiteral = true,
    };
    private static readonly FieldDefinitionModel InstanceField = new(new(Assembly, 0x04000012), Owner, "Value", CliValueKind.I4, false);

    [Fact]
    public void ASizeOfTheTypeCoversIt() =>
        Assert.True(Checker(new Types(0)).Check(new CopyLength(null, Big), Big));

    [Fact]
    public void ASizeOfAnotherTypeCoversNothing() =>
        Assert.False(Checker(new Types(0)).Check(new CopyLength(null, Sized), Big));

    [Theory]
    [InlineData(8, true)]
    [InlineData(4, false)]
    public void AConstantCoversAPrimitiveOfThatSize(int value, bool covers) =>
        Assert.Equal(covers, Checker(new Types(0)).Check(new CopyLength(value, null), Int64Local));

    [Theory]
    [InlineData(16, true)]
    [InlineData(32, false)]
    public void AConstantCoversAStructWithoutInstanceFieldsOfItsDeclaredSize(int value, bool covers) =>
        Assert.Equal(covers, Checker(new Types(16, StaticField, LiteralField)).Check(new CopyLength(value, null), Sized));

    [Fact]
    public void AConstantCoversNoStructWithAnInstanceField() =>
        Assert.False(Checker(new Types(16, StaticField, InstanceField)).Check(new CopyLength(16, null), Fielded));

    [Fact]
    public void AConstantCoversNoStructThatDeclaresNoSize() =>
        Assert.False(Checker(new Types(0, StaticField)).Check(new CopyLength(0, null), Sized));

    [Fact]
    public void AConstantCoversNoInstantiation() =>
        Assert.False(Checker(new Types(8)).Check(new CopyLength(8, null), Pair));

    [Fact]
    public void RequiresItsCollaborators()
    {
        var types = new Types(0);
        Assert.Throws<ArgumentNullException>(() => new CopyCoverageChecker(null!, types));
        Assert.Throws<ArgumentNullException>(() => new CopyCoverageChecker(types, null!));
    }

    private static CopyCoverageChecker Checker(Types types) => new(types, types);

    // One struct definition of the declared size, with the given fields.
    private sealed class Types(int declaredSize, params FieldDefinitionModel[] fields) : ITypeDefinitionResolver, IFieldRepository
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(Owner, "Fixture", "Subject", true, [.. fields.Select(static field => field.Key)], []) { DeclaredSize = declaredSize };

        public FieldDefinitionModel GetField(EntityKey key) => fields.Single(field => field.Key == key);
    }
}
