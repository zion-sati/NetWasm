// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using Xunit;
using static NetWasm.Compiler.Tests.LoopInvariantSlotPlannerTests;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantSlots;

public sealed class CheckedSlotAccessFinderTests
{
    private static readonly Dictionary<(bool, int), CliValueKind> AddressArgument = new() { [(true, 0)] = CliValueKind.ManagedAddress };

    private static (int Index, Slot Slot, bool Address)[] Find(
        ValidatedControlFlowGraph flow, bool objects = true, bool addresses = true, params Slot[] excluded)
    {
        var finder = new CheckedSlotAccessFinder(
            new StackValueOriginAnalysis(), new Accesses(), objects, addresses);
        var blockOf = new int[flow.Graph.MethodBody.Instructions.Length];
        foreach (var block in flow.Graph.Blocks) Array.Fill(blockOf, block.Index, block.StartOffset, block.Instructions.Length);
        return [.. finder.Find(flow, new HashSet<Slot>(excluded), blockOf).Select(static x => (x.Index, x.Slot, x.Address))];
    }

    private static (CilOperation, CilOperand)[] Read(params (CilOperation, CilOperand)[] value) =>
        [.. value, (CilOperation.LoadArrayLength, None), Pop(), Ret()];

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new CheckedSlotAccessFinder(null!, new Accesses(), true, true));
        Assert.Throws<ArgumentNullException>(() => new CheckedSlotAccessFinder(new StackValueOriginAnalysis(), null!, true, true));
    }

    [Fact]
    public void FindsAnObjectAccessOfAnArgumentOrALocal()
    {
        Assert.Equal([(1, (true, 0), false)], Find(Flow(Read(Arg(0)))));
        Assert.Equal([(1, (false, 2), false)], Find(Flow(Read(Local(2)))));
        Assert.Empty(Find(Flow(Read(Arg(0))), objects: false));
    }

    [Fact]
    public void FindsAnAccessThroughAnAddress()
    {
        var flow = Flow([Arg(0), (CilOperation.LoadObject, None), Pop(), Ret()], kinds: AddressArgument);

        Assert.Equal([(1, (true, 0), true)], Find(flow));
        Assert.Empty(Find(flow, objects: false, addresses: false));
    }

    [Fact]
    public void LeavesAnUnalignedAccessThroughAnAddress() =>
        Assert.Empty(Find(Flow([Arg(0), (CilOperation.Unaligned, None), (CilOperation.LoadObject, None), Pop(), Ret()], kinds: AddressArgument)));

    [Fact]
    public void FollowsDupToTheLoad() =>
        Assert.Equal([(3, (true, 0), false)], Find(Flow(
            [Arg(0), (CilOperation.Duplicate, None), (CilOperation.Duplicate, None), (CilOperation.LoadArrayLength, None), Pop(), Pop(), Pop(), Ret()])));

    [Fact]
    public void LeavesAValueNoSlotHolds() =>
        Assert.Empty(Find(Flow(Read((CilOperation.LoadNull, None)))));

    [Fact]
    public void LeavesAValueFromAnotherBlock() =>
        Assert.Empty(Find(Flow(Read(Arg(0), (CilOperation.Branch, new CilOperand.BranchTarget(2))))));

    [Fact]
    public void LeavesAnExcludedSlot() => Assert.Empty(Find(Flow(Read(Arg(0))), excluded: (true, 0)));

    [Fact]
    public void LeavesAnUnreachedInstruction() => Assert.Empty(Find(Flow(Read(Arg(0)), omitted: [1])));

    // An instance method's callers prove `this` for the whole method.
    [Fact]
    public void LeavesTheThisOfAnInstanceMethod()
    {
        var instance = Method(0x06000009, "Own", CliTypeIdentity.Named(new("T"), "T", "C", false), false, CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("i4", CliValueKind.I4)));

        Assert.Empty(Find(Flow(Read(Arg(0)), method: instance)));
        Assert.Equal([(1, (true, 1), false)], Find(Flow(Read(Arg(1)), method: instance)));
        Assert.Equal([(1, (true, 0), true)], Find(Flow(
            [Arg(0), (CilOperation.LoadObject, None), Pop(), Ret()], method: instance, kinds: AddressArgument)));
    }

    // An array length and an object load are checked; a call to an instance method is checked by its callee.
    private sealed class Accesses : IObjectReferenceAccesses
    {
        public (int? Depth, bool Checks) Of(CilInstruction instruction) => instruction.Operation switch
        {
            CilOperation.LoadArrayLength => (1, true),
            CilOperation.LoadObject => (1, true),
            _ => (null, false),
        };
    }
}
