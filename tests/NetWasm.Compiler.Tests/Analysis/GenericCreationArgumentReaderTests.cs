// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static GenericCreationShapes;

public sealed class GenericCreationArgumentReaderTests
{
    private readonly IGenericCreationArgumentReader _reader = Assert.IsAssignableFrom<IGenericCreationArgumentReader>(new GenericCreationArgumentReader());

    [Fact]
    public void ReadsTheGenericTypeAndOneArgumentWhereTheLastIsNull()
    {
        var operations = CreationBody(Helper, Int32, null).Instructions.ToArray();

        var arguments = _reader.Read(operations, 5);

        Assert.NotNull(arguments);
        Assert.Equal(0, arguments.Start);
        Assert.Equal([Helper, Int32], arguments.Types);
    }

    [Fact]
    public void ReadsTheGenericTypeAndTwoArguments()
    {
        var operations = CreationBody(Pair, Int32, Text).Instructions.ToArray();

        var arguments = _reader.Read(operations, 6);

        Assert.NotNull(arguments);
        Assert.Equal(0, arguments.Start);
        Assert.Equal([Pair, Int32, Text], arguments.Types);
    }

    [Fact]
    public void ReadsOnlyTheArgumentsRightBeforeTheCall()
    {
        var prefix = new[] { Instruction(0, CilOperation.LoadNull), Instruction(1, CilOperation.Pop) };
        var operations = prefix.Concat(CreationBody(Helper, Int32, null).Instructions.Select(static instruction =>
            instruction with { Offset = instruction.Offset + 2, NextOffset = instruction.NextOffset + 2 })).ToArray();

        var arguments = _reader.Read(operations, 7);

        Assert.NotNull(arguments);
        Assert.Equal(2, arguments.Start);
    }

    [Fact]
    public void ArgumentsCastToRuntimeTypeAreConstantsToo()
    {
        var operations = new[]
        {
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Helper)),
            Instruction(1, CilOperation.MaterializeType),
            Instruction(2, CilOperation.CastClass, new CilOperand.TypeIdentity(RuntimeType)),
            Instruction(3, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Int32)),
            Instruction(4, CilOperation.MaterializeType),
            Instruction(5, CilOperation.CastClass, new CilOperand.TypeIdentity(RuntimeType)),
            Instruction(6, CilOperation.LoadNull),
            Instruction(7, CilOperation.Call),
        };

        var arguments = _reader.Read(operations, 7);

        Assert.NotNull(arguments);
        Assert.Equal(0, arguments.Start);
        Assert.Equal([Helper, Int32], arguments.Types);
    }

    // A cast to any other type, or one that is no plain named type, is not the RuntimeType cast an argument carries.
    [Theory]
    [InlineData("other type")]
    [InlineData("array of runtime type")]
    public void ACastToAnotherTypeIsNoArgument(string cast)
    {
        var target = cast == "other type" ? Text : CliTypeIdentity.SzArray(RuntimeType);
        var operations = new[]
        {
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Helper)),
            Instruction(1, CilOperation.MaterializeType),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Int32)),
            Instruction(3, CilOperation.MaterializeType),
            Instruction(4, CilOperation.CastClass, new CilOperand.TypeIdentity(target)),
            Instruction(5, CilOperation.LoadNull),
            Instruction(6, CilOperation.Call),
        };

        Assert.Null(_reader.Read(operations, 6));
    }

    public static TheoryData<string> Unreadable() =>
    [
        "argument is not a type",
        "token is not a type token",
        "no type token operand",
        "too few instructions",
        "call first",
    ];

    [Theory]
    [MemberData(nameof(Unreadable))]
    public void AnArgumentThatIsNotAConstantTypeIsNone(string reason)
    {
        var operations = reason switch
        {
            "argument is not a type" => new[]
            {
                Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Helper)),
                Instruction(1, CilOperation.MaterializeType),
                Instruction(2, CilOperation.LoadArgument, new CilOperand.ConstantI4(0)),
                Instruction(3, CilOperation.LoadNull),
                Instruction(4, CilOperation.Call),
            },
            "token is not a type token" => new[]
            {
                Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Helper)),
                Instruction(1, CilOperation.MaterializeType),
                Instruction(2, CilOperation.LoadNull),
                Instruction(3, CilOperation.MaterializeType),
                Instruction(4, CilOperation.LoadNull),
                Instruction(5, CilOperation.Call),
            },
            "no type token operand" => new[]
            {
                Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Helper)),
                Instruction(1, CilOperation.MaterializeType),
                Instruction(2, CilOperation.LoadTypeToken, new CilOperand.None()),
                Instruction(3, CilOperation.MaterializeType),
                Instruction(4, CilOperation.LoadNull),
                Instruction(5, CilOperation.Call),
            },
            "too few instructions" => new[]
            {
                Instruction(0, CilOperation.MaterializeType),
                Instruction(1, CilOperation.LoadNull),
                Instruction(2, CilOperation.Call),
            },
            _ => new[] { Instruction(0, CilOperation.Call) },
        };

        Assert.Null(_reader.Read(operations, operations.Length - 1));
    }
}
