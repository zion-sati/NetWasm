// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// From the loop's entry, only loads come before the array's length.
public sealed class EntryLengthReadProverTests
{
    private static readonly EntryLengthReadProver Prover = new();

    public static TheoryData<string, bool> Shapes() => new()
    {
        { "a local's length", true },
        { "an argument's length", true },
        { "the length after the backward branch", false },
        { "another local's length", false },
        { "the argument of the local's number", false },
        { "the array loaded for something else first", false },
        { "a store first", false },
        { "loads to the backward branch", false },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ShapeReadsTheLengthFirstOrNot(string shape, bool proven)
    {
        // The condition starts at 1 and its backward branch is at 5.
        (CilOperation, CilOperand)[] condition = shape switch
        {
            "a local's length" => [Local(CilOperation.LoadLocal, 1), Op(CilOperation.LoadArrayLength), Op(CilOperation.Nop), Op(CilOperation.Nop)],
            "an argument's length" => [Local(CilOperation.LoadArgument, 1), Op(CilOperation.LoadArrayLength), Op(CilOperation.Nop), Op(CilOperation.Nop)],
            "the length after the backward branch" => [Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), Int(2), Local(CilOperation.LoadLocal, 1)],
            "another local's length" => [Local(CilOperation.LoadLocal, 2), Op(CilOperation.LoadArrayLength), Op(CilOperation.Nop), Op(CilOperation.Nop)],
            "the argument of the local's number" => [Local(CilOperation.LoadArgument, 1), Op(CilOperation.LoadArrayLength), Op(CilOperation.Nop),
                Op(CilOperation.Nop)],
            "the array loaded for something else first" => [Local(CilOperation.LoadLocal, 1), Int(0), Op(CilOperation.LoadArrayElement),
                Op(CilOperation.Nop)],
            "a store first" => [Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 1), Op(CilOperation.LoadArrayLength), Op(CilOperation.Nop)],
            _ => [Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadLocal, 0)],
        };
        var body = Body([], [Op(CilOperation.Nop), .. condition, To(CilOperation.BranchIfTrue, 1), Op(CilOperation.LoadArrayLength), Op(CilOperation.Return)]);
        var variable = shape == "an argument's length" ? (true, 1) : (false, 1);

        Assert.Equal(proven, Prover.Proves(body.Instructions, 1, 5, variable));
    }

    [Fact]
    public void LoadsBeforeTheLengthDoNotCount()
    {
        var body = Body([], Op(CilOperation.Nop), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), Int(2), Local(CilOperation.LoadArgument, 3),
            Local(CilOperation.LoadLocal, 1), Op(CilOperation.LoadArrayLength), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return));

        Assert.True(Prover.Proves(body.Instructions, 1, 7, (false, 1)));
    }
}
