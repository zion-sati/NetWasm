// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class OwnVariablePartReaderTests
{
    private static readonly OwnVariablePartReader Reader = new(Fields, Parts, ArgumentTypes);

    // A method of View, and one that gives a reference to one.
    private static readonly MethodInstanceModel Instance = Method(1, Void, [Pair, To(Pair), Native], View);
    private static readonly MethodInstanceModel Somewhere = Method(2, To(View), []);

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void AnAddressIsFollowedToTheVariableItIsOf(string shape)
    {
        var (constructed, address, expected) = Cases[shape];
        var code = Code(Instance, code => address(code).Drop().Op(CilOperation.Return), constructed);

        Assert.Equal(expected, Reader.Read(code, code.Block.Length - 2, 0));
    }

    // The index counts from the block's first instruction, and the address may come from the block before.
    [Fact]
    public void AnAddressIsFollowedFromAnyBlock()
    {
        var code = Code(Instance, static code => code.Of(IntLocal).Drop().Of(PairLocal).Drop().Op(CilOperation.Return));

        Assert.Equal(Pair, Reader.Read(code with { First = 2, Block = code.Block[2..] }, 1, 0));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new OwnVariablePartReader(null!, Parts, ArgumentTypes));
        Assert.Throws<ArgumentNullException>(() => new OwnVariablePartReader(Fields, null!, ArgumentTypes));
        Assert.Throws<ArgumentNullException>(() => new OwnVariablePartReader(Fields, Parts, null!));
        Assert.Throws<ArgumentNullException>(() => Reader.Read(null!, 0, 0));
    }

    private static readonly Dictionary<string, (bool Constructed, Func<CilBuilder, CilBuilder> Address, CliTypeIdentity? Expected)> Cases = new()
    {
        ["a local"] = (false, static code => code.Of(ViewLocal), View),
        ["an argument"] = (false, static code => code.Local(CilOperation.LoadArgumentAddress, 1), Pair),
        ["a field of a local"] = (false, static code => code.Of(PairLocal).Op(CilOperation.LoadFieldAddress, Left), View),
        ["a field of a field"] = (false, static code => code.Of(PairLocal).Op(CilOperation.LoadFieldAddress, Left)
            .Op(CilOperation.LoadFieldAddress, Length), Int32),
        ["a field another type declares"] = (false, static code => code.Of(ViewLocal).Op(CilOperation.LoadFieldAddress, Left), null),
        ["a new object"] = (true, static code => code.Argument(0), View),
        ["a caller's object"] = (false, static code => code.Argument(0), null),
        ["a constructor's argument"] = (true, static code => code.Argument(2), null),
        ["a field of a caller's"] = (false, static code => code.Argument(2).Op(CilOperation.LoadFieldAddress, Left), null),
        ["a receiver stored to"] = (true, static code => code.Argument(0).Local(CilOperation.StoreArgument, 0).Argument(0), null),
        ["a receiver whose own address is taken"] = (true, static code => code.Local(CilOperation.LoadArgumentAddress, 0).Drop().Argument(0), null),
        ["a pointer"] = (false, static code => code.Argument(3), null),
        ["a reference made of a pointer"] = (false, static code => code.Argument(3).Set(AddressLocal).Get(AddressLocal), null),
        ["a call's result"] = (false, static code => code.Call(Somewhere), null),
        ["one of two addresses"] = (false, static code => code.Int(1).Branch(CilOperation.BranchIfTrue, "other").Of(ViewLocal)
            .Branch(CilOperation.Branch, "end").Label("other").Of(ViewLocal).Label("end"), null),
    };
}
