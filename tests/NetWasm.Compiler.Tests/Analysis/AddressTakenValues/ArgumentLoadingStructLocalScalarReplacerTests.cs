// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Fusion;
using NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads;
using Xunit;

using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads.ArgumentLoadsKit;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

public sealed class ArgumentLoadingStructLocalScalarReplacerTests
{
    [Fact]
    public void TheReplacerSeesTheLoadsRightBeforeTheCall()
    {
        var body = Passing(new CilBuilder().Load(0).Argument(0).Made().Call(TakeTwo).Return());

        Assert.Equal(["Call M3", "StoreLocal 2", "LoadLocal 0", "LoadArgument 0", "LoadLocal 2", "Call M2", "Return"], Lines(Rewrite(body)));
    }

    // A branch to the pushes before the call goes to the load they now start with.
    [Fact]
    public void ABranchLandsAheadOfTheLoad()
    {
        var result = Rewrite(ArgumentLoadsKit.Passing(new CilBuilder().Load(0).Argument(1).Branch(CilOperation.BranchIfTrue, "end").Op(CilOperation.Nop)
            .Label("end").Constant(1).Call(Take).Return()));

        Assert.Equal(["LoadArgument 1", "BranchIfTrue", "Nop", "LoadLocal 0", "LoadInt32", "Call M1", "Return"], Lines(result));
        Assert.Equal(new CilOperand.BranchTarget(3), result.Instructions[1].Operand);
    }

    [Fact]
    public void OtherBodiesStayTheSame()
    {
        var nothingWaits = Passing(new CilBuilder().Load(0).Constant(1).Call(Take).Return());
        var nothingMoves = Passing(new CilBuilder().Address(0).Call(Change).Load(0).Made().Call(Take).Return());
        var waits = Passing(new CilBuilder().Load(0).Made().Call(Take).Return());

        Assert.Same(nothingWaits, Rewrite(nothingWaits));
        Assert.Same(nothingMoves, Rewrite(nothingMoves));
        Assert.Same(waits, Rewrite(waits, enabled: false));
    }

    // The number two paths meet with goes to a local first, and the struct is then loaded right before the call.
    [Fact]
    public void AComputedArgumentMakesRoomForTheLoad()
    {
        var result = Rewrite(Passing(new CilBuilder().Load(0).Chosen().Call(Take).Return()));

        Assert.Equal(["LoadArgument 1", "BranchIfTrue", "LoadInt32", "Branch", "LoadInt32", "StoreLocal 4", "LoadLocal 0", "LoadLocal 4", "Call M1", "Return"],
            Lines(result));
        Assert.Equal(new CilOperand.BranchTarget(5), result.Instructions[3].Operand);
    }

    // The struct goes to a local where the two ways meet, and is loaded from it once the number is made.
    [Fact]
    public void AChosenStructWaitsInALocal()
    {
        var result = Rewrite(Passing(new CilBuilder().Argument(1).Branch(CilOperation.BranchIfTrue, "other").Load(0).Branch(CilOperation.Branch, "end")
            .Label("other").Argument(0).Label("end").Made().Call(Take).Return()));

        Assert.Equal(["LoadArgument 1", "BranchIfTrue", "LoadLocal 0", "Branch", "LoadArgument 0", "StoreLocal 4", "Call M3", "StoreLocal 2", "LoadLocal 4", "LoadLocal 2", "Call M1", "Return"],
            Lines(result));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var (stacks, origins, structs, joins, arguments, loads, replacer) =
            (ValidatedStacks.Create(), new StackValueOriginAnalysis(), new WaitingStructDetector(SlotTypes), Joins(), Keeper(), Waiting(), new Unchanged());
        Assert.Throws<ArgumentNullException>(() => new ArgumentLoadingStructLocalScalarReplacer(null!, stacks, origins, structs, joins, arguments, loads, replacer, true));
        Assert.Throws<ArgumentNullException>(() => new ArgumentLoadingStructLocalScalarReplacer(graphs, null!, origins, structs, joins, arguments, loads, replacer, true));
        Assert.Throws<ArgumentNullException>(() => new ArgumentLoadingStructLocalScalarReplacer(graphs, stacks, null!, structs, joins, arguments, loads, replacer, true));
        Assert.Throws<ArgumentNullException>(() => new ArgumentLoadingStructLocalScalarReplacer(graphs, stacks, origins, null!, joins, arguments, loads, replacer, true));
        Assert.Throws<ArgumentNullException>(() => new ArgumentLoadingStructLocalScalarReplacer(graphs, stacks, origins, structs, null!, arguments, loads, replacer, true));
        Assert.Throws<ArgumentNullException>(() => new ArgumentLoadingStructLocalScalarReplacer(graphs, stacks, origins, structs, joins, null!, loads, replacer, true));
        Assert.Throws<ArgumentNullException>(() => new ArgumentLoadingStructLocalScalarReplacer(graphs, stacks, origins, structs, joins, arguments, null!, replacer, true));
        Assert.Throws<ArgumentNullException>(() => new ArgumentLoadingStructLocalScalarReplacer(graphs, stacks, origins, structs, joins, arguments, loads, null!, true));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }

    private static CilMethodBody Rewrite(CilMethodBody body, bool enabled = true) =>
        new ArgumentLoadingStructLocalScalarReplacer(new ControlFlowGraphBuilderFactory().Create(), ValidatedStacks.Create(), new StackValueOriginAnalysis(),
            new WaitingStructDetector(SlotTypes), Joins(), Keeper(), Waiting(), new Unchanged(), enabled).Rewrite(body);

    private sealed class Unchanged : IStructLocalScalarReplacer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }
}
