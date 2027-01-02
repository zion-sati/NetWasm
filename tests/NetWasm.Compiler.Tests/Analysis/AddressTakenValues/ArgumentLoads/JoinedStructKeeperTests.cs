// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads.ArgumentLoadsKit;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads;

public sealed class JoinedStructKeeperTests
{
    [Fact]
    public void AStructThatTwoWaysLeaveOnTheStackGoesThroughALocal()
    {
        var result = Keep(Meeting().Constant(1).Call(Take).Return());

        Assert.Equal(["LoadArgument 1", "BranchIfTrue", "LoadLocal 0", "Branch", "LoadArgument 0", "StoreLocal 4", "LoadLocal 4", "LoadInt32", "Call M1", "Return"], Lines(result));
        Assert.Equal(new CilOperand.BranchTarget(5), result.Instructions[3].Operand);
        Assert.Equal(Pair, result.LocalSignatureTypes[4]);
        Assert.Equal(CliValueKind.ValueType, result.Locals[4]);
    }

    // The second struct is chosen with the first under it.
    [Fact]
    public void EachMeetingHasALocalOfItsOwn()
    {
        var result = Keep(Meeting().Op(CilOperation.Nop).Argument(1).Branch(CilOperation.BranchIfTrue, "third").Load(1).Branch(CilOperation.Branch, "both")
            .Label("third").Load(0).Label("both").Constant(1).Call(TakeTwo).Return());

        Assert.Equal(["StoreLocal 4", "LoadLocal 4", "StoreLocal 5", "LoadLocal 5"], Lines(result).Where(static line => line.EndsWith('4') || line.EndsWith('5')));
        Assert.Equal([Pair, Pair], result.LocalSignatureTypes[4..]);
    }

    // A store already takes the struct, a way brings one that no load made, a number meets, and nothing is on the stack.
    [Fact]
    public void OtherMeetingsStayTheSame()
    {
        Same(Meeting().Local(CilOperation.StoreLocal, 1).Return());
        Same(new CilBuilder().Argument(1).Branch(CilOperation.BranchIfTrue, "other").Load(0).Branch(CilOperation.Branch, "end")
            .Label("other").Call(MakePair).Label("end").Constant(1).Call(Take).Return());
        Same(new CilBuilder().Chosen().Op(CilOperation.Pop).Return());
        Same(new CilBuilder().Argument(1).Branch(CilOperation.BranchIfTrue, "end").Op(CilOperation.Nop).Label("end").Return());
        Same(new CilBuilder().Load(0).Constant(1).Call(Take).Return());
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (entries, joins) = (new NonFallthroughEntryFinder(), new StructLocalJoinFinder());
        Assert.Throws<ArgumentNullException>(() => new JoinedStructKeeper(null!, joins, Passed()));
        Assert.Throws<ArgumentNullException>(() => new JoinedStructKeeper(entries, null!, Passed()));
        Assert.Throws<ArgumentNullException>(() => new JoinedStructKeeper(entries, joins, null!));
        Assert.Throws<ArgumentNullException>(() => Joins().Keep(null!));
    }

    private static readonly MethodInstanceModel MakePair = Method(5, Pair);

    // One of two structs.
    private static CilBuilder Meeting() => new CilBuilder().Argument(1).Branch(CilOperation.BranchIfTrue, "other").Load(0).Branch(CilOperation.Branch, "end")
        .Label("other").Argument(0).Label("end");

    private static CilMethodBody Keep(CilBuilder code) => Joins().Keep(Read(code));

    private static void Same(CilBuilder code)
    {
        var body = Read(code);
        Assert.Same(body.Body, Joins().Keep(body));
    }
}
