// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class LookupAnswerWriterTests
{
    private readonly LookupWorld _world = new();
    private readonly CliTypeIdentity _box;
    private readonly MethodInstanceModel _method;
    private readonly MethodInstanceModel _associatedProperty;

    public LookupAnswerWriterTests()
    {
        _box = _world.Type("Box");
        var methods = new DeclaredMethodResolver(_world, _world);
        _method = methods.Resolve(_box, _world.Method(_box, "Run", []));
        _associatedProperty = methods.Resolve(_box, _world.Method(_box, "get_AssociatedProperty", []));
    }

    [Fact]
    public void NoMemberIsNull() => Check(null, (CilOperation.LoadNull, new CilOperand.None()));

    [Fact]
    public void AMethodIsItsDescriptor() => Check(LookupMember.Of(_box, _method, ownTypeOnly: false),
        (CilOperation.LoadMethodToken, new CilOperand.MethodInstance(_method)),
        (CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(_box)),
        (CilOperation.MaterializeMethod, new CilOperand.Index(2)));

    [Fact]
    public void APropertyIsItsAccessorsAssociatedProperty() => Check(LookupMember.Of(_box, _method, ownTypeOnly: false, LookupWorld.Int, []),
        (CilOperation.LoadMethodToken, new CilOperand.MethodInstance(_method)),
        (CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(_box)),
        (CilOperation.MaterializeMethod, new CilOperand.Index(2)),
        (CilOperation.CallVirtual, new CilOperand.MethodInstance(_associatedProperty)));

    [Fact]
    public void AFieldIsItsDescriptor()
    {
        var field = new FieldInstanceModel(_world.Field(_box, "Value", LookupWorld.Int), _box, LookupWorld.Int);
        Check(LookupMember.Of(_box, field, ownTypeOnly: false),
            (CilOperation.LoadFieldToken, new CilOperand.FieldInstance(field)),
            (CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(_box)),
            (CilOperation.MaterializeField, new CilOperand.Index(2)));
    }

    // The receiver's Type object goes first.
    private void Check(LookupMember? member, params (CilOperation Operation, CilOperand Operand)[] answer)
    {
        AttributeCilFragment written = new LookupAnswerWriter(_associatedProperty).Write(member);

        Assert.Equal([(CilOperation.Pop, new CilOperand.None()), .. answer],
            written.Instructions.Select(instruction => (instruction.Operation, instruction.Operand)));
        Assert.Equal(Enumerable.Range(0, answer.Length + 1), written.Instructions.Select(instruction => instruction.Offset));
        Assert.Empty(written.LocalTypes);
        Assert.Equal(2, written.MaxStack);
    }
}
