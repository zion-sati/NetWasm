// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.RvaSpans;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.RvaSpans.RvaSpanFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RvaSpans;

public sealed class RvaSpanFieldReaderTests
{
    private readonly RvaSpanFieldReader _reader = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var instruction = Load(Length);

        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, Data));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(instruction, null!));
    }

    [Fact]
    public void ALoadOfEitherOfTheSpansOwnFieldsIsNamedByThatField()
    {
        Assert.Equal("_length", _reader.Read(Load(Length), Data));
        Assert.Equal("_reference", _reader.Read(Load(Reference), Data));
    }

    [Fact]
    public void AFieldOfAnotherTypeIsNotTheSpansField() => Assert.Null(_reader.Read(Load(Other), Data));

    [Fact]
    public void ALoadWithoutAFieldIsNotTheSpansField() =>
        Assert.Null(_reader.Read(Instruction(CilOperation.LoadField, new CilOperand.None()), Data));

    [Fact]
    public void AnotherOperationOnTheSpansFieldIsNotAFieldLoad() =>
        Assert.Null(_reader.Read(Instruction(CilOperation.Pop, new CilOperand.FieldInstance(Length)), Data));

    private static CilInstruction Load(FieldInstanceModel field) =>
        Instruction(CilOperation.LoadField, new CilOperand.FieldInstance(field));

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
