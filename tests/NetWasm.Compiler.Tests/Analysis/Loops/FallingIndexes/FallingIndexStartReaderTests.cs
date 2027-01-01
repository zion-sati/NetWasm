// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FallingIndexes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FallingIndexes;

// Local 1 is the index and local 2 the length; the loop's jump is at "jump".
public sealed class FallingIndexStartReaderTests
{
    private static int? Read(IntegerCode code)
    {
        var body = code.Label("jump").Go(CilOperation.Branch, "end").Label("end").Load(0).Op(CilOperation.Return).Body();
        return new FallingIndexStartReader().Read(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body), code["jump"], 1);
    }

    private static IntegerCode Below(int step = 1) => new IntegerCode().Load(2).Op(CilOperation.Nop).Ld(step).Op(CilOperation.Subtract).Store(1);

    [Theory]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void AnIndexStartsBelowTheLengthItTakesSomethingFrom(int step) => Assert.Equal(2, Read(Below(step)));

    [Fact]
    public void WhatComesBetweenMayStoreAnythingElse() => Assert.Equal(2, Read(Below().Ld(0).Store(0).Op(CilOperation.Nop)));

    public static TheoryData<string> OtherNames() => [.. Others().Keys];

    private static Dictionary<string, Func<IntegerCode>> Others() => new()
    {
        ["no store"] = () => new IntegerCode().Ld(3).Store(0),
        ["nothing at all"] = () => new IntegerCode(),
        ["the length itself"] = () => Below(0),
        ["more than the length"] = () => Below(-1),
        ["a sum"] = () => new IntegerCode().Load(2).Ld(1).Op(CilOperation.Add).Store(1),
        ["a number"] = () => new IntegerCode().Ld(5).Store(1),
        ["a value from nowhere"] = () => new IntegerCode().Op(CilOperation.Nop).Store(1),
        ["a number alone in the method"] = () => new IntegerCode().Op(CilOperation.Nop).Op(CilOperation.Subtract).Store(1),
        ["a difference with no length before it"] = () => new IntegerCode().Op(CilOperation.Nop).Ld(1).Op(CilOperation.Subtract).Store(1),
        ["a difference of two locals"] = () => new IntegerCode().Load(2).Load(0).Op(CilOperation.Subtract).Store(1),
        ["an argument's length"] = () => new IntegerCode().Arg(2).Ld(1).Op(CilOperation.Subtract).Store(1),
        ["a length stored after the index"] = () => Below().Ld(0).Store(2),
        ["a later store of the index"] = () => Below().Ld(0).Store(1),
        ["a branch away before the jump"] = () => Below().Load(0).Go(CilOperation.BranchIfTrue, "end"),
        ["a branch to the jump"] = () => new IntegerCode().Load(0).Go(CilOperation.BranchIfTrue, "jump").Load(2).Ld(1).Op(CilOperation.Subtract).Store(1),
        ["a branch to the store"] = () => new IntegerCode().Ld(7).Load(0).Go(CilOperation.BranchIfTrue, "store").Op(CilOperation.Pop)
            .Load(2).Ld(1).Op(CilOperation.Subtract).Label("store").Store(1),
        ["a branch into the difference"] = () => new IntegerCode().Ld(7).Load(0).Go(CilOperation.BranchIfTrue, "step").Op(CilOperation.Pop)
            .Load(2).Label("step").Ld(1).Op(CilOperation.Subtract).Store(1),
    };

    [Theory]
    [MemberData(nameof(OtherNames))]
    public void AnyOtherStartSaysNothing(string name) => Assert.Null(Read(Others()[name]()));
}
