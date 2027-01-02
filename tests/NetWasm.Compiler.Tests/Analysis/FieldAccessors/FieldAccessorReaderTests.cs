// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.FieldAccessors;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.FieldAccessors;

public sealed class FieldAccessorReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("FieldAccessors");
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly EntityKey Elsewhere = new(Assembly, 0x02000002);
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Assembly, "Fixture", "Box", isValueType: false);
    private static readonly CliTypeIdentity Integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Short = CliTypeIdentity.Primitive("i2", CliValueKind.I4);
    private static readonly CliTypeIdentity Nothing = CliTypeIdentity.FromStackKind(CliValueKind.Void);

    // The field named by its definition, and as one of a closed type; a nop is nothing the method does.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGetterIsItsLoadAndASetterItsStore(bool constructed)
    {
        var field = Field(constructed ? Constructed() : null);
        var owner = constructed ? Constructed() : Box;

        Assert.Equal(CilOperation.LoadField, Read(Method(owner, Integer), I(0, CilOperation.Nop), Argument(1, 0), Access(2, CilOperation.LoadField, field), Return(3))?.Operation);
        var store = Read(Method(owner, Nothing, Integer), Argument(0, 0), Argument(1, 1), Access(2, CilOperation.StoreField, field), Return(3));
        Assert.Equal((CilOperation.StoreField, field), (store!.Operation, store.Operand));
    }

    [Fact]
    public void AMethodThatDoesMoreOrLessIsNone()
    {
        var getter = Method(Box, Integer);
        var setter = Method(Box, Nothing, Integer);
        var field = Field();
        Assert.Null(Read(getter, Argument(0, 0), Access(1, CilOperation.LoadField, field), I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(3, CilOperation.Add), Return(4)));
        Assert.Null(Read(getter, Argument(0, 0), I(1, CilOperation.LoadNull), Return(2)));
        // Another object's field, and a value that is not the one passed.
        Assert.Null(Read(Method(Box, Integer, Box), Argument(0, 1), Access(1, CilOperation.LoadField, field), Return(2)));
        Assert.Null(Read(getter, Argument(0, 1), Access(1, CilOperation.LoadField, field), Return(2)));
        Assert.Null(Read(setter, Argument(0, 0), Argument(1, 0), Access(2, CilOperation.StoreField, field), Return(3)));
        Assert.Null(Read(setter, Argument(0, 0), I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Access(2, CilOperation.StoreField, field), Return(3)));
        Assert.Null(Read(Method(Box, Nothing, Integer, Integer), Argument(0, 0), Argument(1, 1), Access(2, CilOperation.StoreField, field), Return(3)));
    }

    // The call converts what it passes and what it returns to the signature's types, which the access alone does not.
    [Fact]
    public void AFieldOfAnotherTypeThanTheMethodPassesIsNone()
    {
        var field = Field();
        Assert.Null(Read(Method(Box, Short), Argument(0, 0), Access(1, CilOperation.LoadField, field), Return(2)));
        Assert.Null(Read(Method(Box, Nothing, Short), Argument(0, 0), Argument(1, 1), Access(2, CilOperation.StoreField, field), Return(3)));
    }

    [Fact]
    public void AStaticFieldOrOneOfAnotherTypeIsNone()
    {
        var getter = Method(Box, Integer);
        Assert.Null(Read(getter, Argument(0, 0), Access(1, CilOperation.LoadField, Field(isStatic: true)), Return(2)));
        Assert.Null(Read(getter, Argument(0, 0), Access(1, CilOperation.LoadField, Field(owner: Elsewhere)), Return(2)));
        var closed = Method(Constructed(), Integer);
        Assert.Null(Read(closed, Argument(0, 0), Access(1, CilOperation.LoadField, Field(Constructed(), isStatic: true)), Return(2)));
        Assert.Null(Read(closed, Argument(0, 0), Access(1, CilOperation.LoadField, Field(Constructed(), owner: Elsewhere)), Return(2)));
        Assert.Null(Read(closed, Argument(0, 0), Access(1, CilOperation.LoadField, Field(Box)), Return(2)));
        // The definition alone does not say of which closed type the field is.
        Assert.Null(Read(closed, Argument(0, 0), Access(1, CilOperation.LoadField, Field()), Return(2)));
        Assert.Null(Read(getter, Argument(0, 0), Access(1, CilOperation.LoadField, new CilOperand.None()), Return(2)));
    }

    [Fact]
    public void AStaticMethodOrOneWithRegionsIsNone()
    {
        CilInstruction[] body = [Argument(0, 0), Access(1, CilOperation.LoadField, Field()), Return(2)];
        var getter = Method(Box, Integer);
        Assert.Null(Read(getter with { Definition = getter.Definition with { IsStatic = true } }, body));
        Assert.Null(new FieldAccessorReader(Fields()).Read(getter,
            new(getter.Definition, 2, [], [.. body]) { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] }));
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var getter = Method(Box, Integer);
        Assert.Throws<ArgumentNullException>(() => new FieldAccessorReader(null!));
        Assert.Throws<ArgumentNullException>(() => new FieldAccessorReader(Fields()).Read(null!, new(getter.Definition, 1, [], [Return(0)])));
        Assert.Throws<ArgumentNullException>(() => new FieldAccessorReader(Fields()).Read(getter, null!));
    }

    private readonly Dictionary<EntityKey, FieldDefinitionModel> _fields = [];

    private CilInstruction? Read(MethodInstanceModel method, params CilInstruction[] body) =>
        new FieldAccessorReader(Fields()).Read(method, new(method.Definition, 2, [], [.. body]));

    private GivenFields Fields() => new(_fields);

    private CilOperand Field(CliTypeIdentity? of = null, bool isStatic = false, EntityKey? owner = null)
    {
        var field = new FieldDefinitionModel(new(Assembly, 0x04000001 + _fields.Count), owner ?? Owner, "Value", Integer, isStatic: isStatic);
        _fields.Add(field.Key, field);
        return of is null ? new CilOperand.Entity(field.Key) : new CilOperand.FieldInstance(new(field, of, Integer));
    }

    private static CliTypeIdentity Constructed() => CliTypeIdentity.GenericInstantiation(Box, [Integer]);

    private static MethodInstanceModel Method(CliTypeIdentity owner, CliTypeIdentity returns, params CliTypeIdentity[] parameters)
    {
        var signature = MethodSignatureModel.Create(returns, parameters);
        return new(new(new(Assembly, 0x06000001), Owner, "Accessor", false, signature, 1), owner, [], signature);
    }

    private static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    private static CilInstruction Argument(int offset, int index) => I(offset, CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilInstruction Access(int offset, CilOperation operation, CilOperand field) => I(offset, operation, field);

    private static CilInstruction Return(int offset) => I(offset, CilOperation.Return);

    private sealed class GivenFields(Dictionary<EntityKey, FieldDefinitionModel> fields) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => fields[key];
    }
}
