// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Fusion;
using NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads;

// A method of a Pair and a number, with two Pairs and a number of its own, that passes Pairs to other methods.
internal static class ArgumentLoadsKit
{
    internal static readonly MethodInstanceModel Take = Method(1, ReturnedArgumentsKit.Void, Pair, Number);
    internal static readonly MethodInstanceModel TakeTwo = Method(2, ReturnedArgumentsKit.Void, Pair, Pair, Number);
    internal static readonly MethodInstanceModel Make = Method(3, Number);
    internal static readonly MethodInstanceModel Change = Method(4, ReturnedArgumentsKit.Void, Ref(Pair));

    internal static readonly ISlotDeclaredTypeReader SlotTypes = new SlotDeclaredTypeReader(new ArgumentTypeReader());

    internal static PassedStructReader Passed(PairShapes? shapes = null) => new(SlotTypes, shapes ?? new PairShapes());

    internal static MovableStructLoadFinder Movable(PairShapes? shapes = null) => new(new UnwrittenLoadFinder(), Passed(shapes));

    internal static JoinedStructKeeper Joins() => new(new NonFallthroughEntryFinder(), new StructLocalJoinFinder(), Passed());

    internal static WaitingStructLoadFinder Waiting(PairShapes? shapes = null) => new(new NonFallthroughEntryFinder(), Movable(shapes), new LastPushFinder());

    internal static ComputedArgumentKeeper Keeper() => new(new NonFallthroughEntryFinder(), Movable(), new LastPushFinder());

    internal static CilMethodBody Passing(CilBuilder code) => Body([Pair, Number], [Pair, Pair, Number, Large], code);

    internal static AddressedBody Read(CilBuilder code)
    {
        var body = Passing(code);
        var validated = ValidatedStacks.Create().Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
        return new(body, validated, new StackValueOriginAnalysis().Analyze(validated));
    }

    extension(CilBuilder code)
    {
        internal CilBuilder Load(int local) => code.Local(CilOperation.LoadLocal, local);

        internal CilBuilder Argument(int argument) => code.Local(CilOperation.LoadArgument, argument);

        internal CilBuilder Constant(int value) => code.Op(CilOperation.LoadInt32, value);

        // Makes a number and passes it from its local, as a second argument that needs one.
        internal CilBuilder Made() => code.Call(Make).Local(CilOperation.StoreLocal, 2).Load(2);

        // A number on the stack that one of two paths made.
        internal CilBuilder Chosen(string label = "one") => code.Argument(1).Branch(CilOperation.BranchIfTrue, label).Constant(1)
            .Branch(CilOperation.Branch, label + "end").Label(label).Constant(2).Label(label + "end");
    }
}

// Pair has two fields and Large five.
internal sealed class PairShapes(bool declaredSize = false) : IStructSplitShapes
{
    public StructSplitShape? Shape(CliTypeIdentity type) =>
        type == Pair ? new([], declaredSize, 2) : type == Large ? new([], false, 5) : null;
}
