// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class StoredValueFinderTests
{
    private const int Value = 2;

    private readonly StoredValueFinder _finder = new();

    // The value is instruction 2, and each case ends in the store that takes it.
    [Theory]
    [InlineData("stfld")]
    [InlineData("nop stfld")]
    [InlineData("volatile stfld")]
    [InlineData("unaligned stfld")]
    [InlineData("conv.i8 stfld")]
    [InlineData("conv.i stfld")]
    [InlineData("conv.u stfld")]
    [InlineData("dup stloc.0 stfld")]
    [InlineData("dup stloc.0 dup stloc.1 stfld")]
    [InlineData("dup stsfld stsfld")]
    [InlineData("dup stsfld conv.i8 stsfld")]
    [InlineData("dup stsfld stfld")]
    // a = b = value, of two instance fields: the store of b, and the store of a after it.
    [InlineData("dup stloc.0 stfld ldloc.0 stfld")]
    [InlineData("dup stloc.0 stfld ldloc.0 conv.i8 stfld")]
    [InlineData("dup stloc.0 volatile stfld ldloc.0 volatile stfld")]
    // a = b = c = value.
    [InlineData("dup stloc.0 stfld ldloc.0 dup stloc.1 stfld ldloc.1 stfld")]
    // The local's copy is under another local's.
    [InlineData("dup stloc.0 dup stloc.1 stfld ldloc.0 stfld")]
    public void AStoreTakesTheValueItsCopiesKeep(string after) => Assert.Equal(Value, Find(after));

    [Theory]
    // Without the copy, the store before takes the value, and what this one takes was pushed earlier.
    [InlineData("stloc.0 stfld", 3)]
    [InlineData("stsfld stsfld", 3)]
    // A local loaded elsewhere than after a store holds whatever it was given.
    [InlineData("ldloc.0 stfld", 3)]
    [InlineData("dup stloc.0 ldloc.0 stfld", 5)]
    public void AStoreTakesTheLastValuePushedOtherwise(string after, int expected) => Assert.Equal(expected, Find(after));

    [Theory]
    // The store before the load took another value than the local's.
    [InlineData("stfld ldloc.0 stfld")]
    [InlineData("dup stloc.1 stfld ldloc.0 stfld")]
    public void ALocalThatDoesNotKeepTheStoredValueShowsNone(string after) => Assert.Null(Find(after));

    [Fact]
    public void AStoreWithNothingBeforeItShowsNoValue()
    {
        var instructions = Body(Instruction(0, CilOperation.Volatile), Instruction(1, CilOperation.StoreStaticField),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(0)), Instruction(3, CilOperation.StoreStaticField)).Instructions;

        Assert.Null(_finder.Find(instructions, 0));
        Assert.Null(_finder.Find(instructions, 1));
        Assert.Equal(2, _finder.Find(instructions, 3));
    }

    // A local's store or load that begins the method has no copy or store before it.
    [Fact]
    public void AMethodsFirstInstructionIsAValue()
    {
        var instructions = Body(Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(1, CilOperation.StoreStaticField), Instruction(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(3, CilOperation.StoreStaticField)).Instructions;

        Assert.Equal(0, _finder.Find(instructions, 1));
        Assert.Equal(0, _finder.Find([instructions[2], instructions[3]], 1));
    }

    private int? Find(string after)
    {
        var instructions = new List<CilInstruction>
        {
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(Value, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        };
        foreach (var name in after.Split(' ')) instructions.Add(Named(instructions.Count, name));
        return _finder.Find([.. instructions], instructions.Count - 1);
    }

    private static CilInstruction Named(int offset, string name) => name switch
    {
        "nop" => Instruction(offset, CilOperation.Nop),
        "volatile" => Instruction(offset, CilOperation.Volatile),
        "unaligned" => Instruction(offset, CilOperation.Unaligned),
        "conv.i8" => Instruction(offset, CilOperation.ConvertInt64),
        "conv.i" => Instruction(offset, CilOperation.ConvertNativeInt),
        "conv.u" => Instruction(offset, CilOperation.ConvertNativeUInt),
        "dup" => Instruction(offset, CilOperation.Duplicate),
        "stfld" => Instruction(offset, CilOperation.StoreField),
        "stsfld" => Instruction(offset, CilOperation.StoreStaticField),
        "stloc.0" or "stloc.1" => Instruction(offset, CilOperation.StoreLocal, new CilOperand.Index(name[^1] - '0')),
        _ => Instruction(offset, CilOperation.LoadLocal, new CilOperand.Index(name[^1] - '0')),
    };
}
