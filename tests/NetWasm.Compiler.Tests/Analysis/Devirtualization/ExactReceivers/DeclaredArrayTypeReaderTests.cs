// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;
using System;
using System.Linq;
using static NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers.ReceiverFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers;

public sealed class DeclaredArrayTypeReaderTests
{
    private static readonly FieldDefinitionModel Field = new(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "F", Integers, false);

    private static CliTypeIdentity? Read(CilOperation operation, CilOperand? operand) =>
        new DeclaredArrayTypeReader(new Fields()).Read(At(0, operation, operand));

    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.LoadStaticField)]
    public void ReadsAFieldsDeclaredType(CilOperation operation)
    {
        Assert.Equal(Longs, Read(operation, new CilOperand.FieldInstance(new(Field, Base, Longs))));
        Assert.Equal(Integers, Read(operation, new CilOperand.Entity(Field.Key)));
    }

    [Fact]
    public void ReadsTheArrayACreationMakes() =>
        Assert.Equal(Integers, Read(CilOperation.NewArray, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.I4))));

    [Fact]
    public void ReadsNothingElse() => Assert.Null(Read(CilOperation.LoadNull, null));

    [Fact]
    public void RequiresTheFields() => Assert.Throws<ArgumentNullException>(() => new DeclaredArrayTypeReader(null!));

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => key == Field.Key ? Field : throw new InvalidOperationException();
    }
}
