// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// Where each reader looks for a loop's update, with the parser reading the statement that ends at the store it is given.
// The loop is a nop at its head (0), its body, then its condition.
public sealed class CounterUpdateReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("CounterUpdateUnitTests");
    private static readonly MethodDefinitionModel Owner =
        new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 0);

    [Theory]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.Subtract)]
    public void TheUpdateBeforeTheConditionEndsAtTheLastStatement(CilOperation operation)
    {
        var parser = new Parser((1, 4, 2));

        Assert.Equal((1, 4, 2), new UpdateBeforeConditionReader(parser, operation).Read(Loop(Statement(operation)), 0));

        Assert.Equal((0, 4, operation), Assert.Single(parser.Asked));
    }

    [Fact]
    public void AnUpdateThatBeginsBeforeTheLoopIsNone()
    {
        Assert.Null(new UpdateBeforeConditionReader(new Parser((-1, 4, 2)), CilOperation.Add).Read(Loop(Statement(CilOperation.Add)), 0));
        Assert.Null(new UpdateBeforeConditionReader(new Parser(null), CilOperation.Add).Read(Loop(Statement(CilOperation.Add)), 0));
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 5)]
    public void TheUpdateAtTheHeadIsTheFirstStatement(bool native, int store)
    {
        var parser = new Parser((1, store, 2));

        Assert.Equal((1, store, 2), new UpdateAtHeadReader(parser).Read(Loop(Statement(CilOperation.Subtract, native)), 0));

        Assert.Equal((0, store, CilOperation.Subtract), Assert.Single(parser.Asked));
    }

    [Fact]
    public void AnUpdateAtTheHeadThatBeginsLaterIsNone()
    {
        Assert.Null(new UpdateAtHeadReader(new Parser((2, 4, 2))).Read(Loop(Statement(CilOperation.Subtract)), 0));
        Assert.Null(new UpdateAtHeadReader(new Parser(null)).Read(Loop(Statement(CilOperation.Subtract)), 0));
        // A body too short to hold an update is not parsed.
        var parser = new Parser((1, 1, 1));
        Assert.Null(new UpdateAtHeadReader(parser).Read(Loop([I(CilOperation.Nop)]), 0));
        Assert.Empty(parser.Asked);
    }

    [Theory]
    [InlineData("a step of two", true)]
    [InlineData("a widened step", true)]
    [InlineData("a step of zero", false)]
    [InlineData("a widened step of an int32 counter", false)]
    [InlineData("another operation", false)]
    [InlineData("another local read", false)]
    [InlineData("another local stored", false)]
    [InlineData("a step that is no constant", false)]
    [InlineData("a branch into it", false)]
    [InlineData("nothing before the step", false)]
    public void ParsesTheStatementThatEndsAtTheStore(string shape, bool parsed)
    {
        var native = shape is "a widened step" or "a widened step of an int32 counter";
        var statement = Statement(shape == "another operation" ? CilOperation.Multiply : CilOperation.Add, native, shape == "a step of zero" ? 0 : 2);
        if (shape == "another local read") statement[0] = I(CilOperation.LoadLocal, 1);
        if (shape == "another local stored") statement[^1] = I(CilOperation.StoreLocal, 1);
        if (shape == "a step that is no constant") statement[1] = I(CilOperation.LoadLocal, 1);
        if (shape == "nothing before the step") statement = statement[2..];
        var loop = Loop(statement, shape == "a widened step" ? CliValueKind.NativeInt : CliValueKind.I4, shape == "a branch into it" ? [2] : []);

        var update = new CounterUpdateParser().Parse(loop, 0, statement.Length, CilOperation.Add);

        Assert.Equal(parsed ? (1, statement.Length, 2) : ((int, int, int)?)null, update);
    }

    [Fact]
    public void RequireTheirParser()
    {
        Assert.Throws<ArgumentNullException>(() => new UpdateBeforeConditionReader(null!, CilOperation.Add));
        Assert.Throws<ArgumentNullException>(() => new UpdateAtHeadReader(null!));
    }

    // `ldloc 0; ldc.i4 step [conv.i]; op; stloc 0`.
    private static CilInstruction[] Statement(CilOperation operation, bool native = false, int step = 2) =>
    [
        I(CilOperation.LoadLocal, 0), new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(step)),
        .. native ? [I(CilOperation.ConvertNativeInt)] : Array.Empty<CilInstruction>(), I(operation), I(CilOperation.StoreLocal, 0),
    ];

    private static ByRefLoop Loop(CilInstruction[] body, CliValueKind counter = CliValueKind.I4, HashSet<int>? targets = null)
    {
        CilInstruction[] code = [I(CilOperation.Nop), .. body, I(CilOperation.LoadLocal, 0), I(CilOperation.LoadArgument, 0), I(CilOperation.Nop)];
        var method = new CilMethodBody(Owner, 3, [counter, CliValueKind.I4],
            [.. code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]);
        return new(method, 0, body.Length + 1, code.Length - 1, targets ?? []);
    }

    private static CilInstruction I(CilOperation operation, int? value = null) =>
        new(0, 1, operation, value is { } index ? new CilOperand.Index(index) : new CilOperand.None());

    private sealed class Parser((int Load, int Store, int Step)? update) : ICounterUpdateParser
    {
        public List<(int Counter, int Store, CilOperation Operation)> Asked { get; } = [];

        public (int Load, int Store, int Step)? Parse(ByRefLoop loop, int counter, int store, CilOperation operation)
        {
            Asked.Add((counter, store, operation));
            return update;
        }
    }
}
