// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NullChecks.Receivers;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers.ReceiverGraphs;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers;

public sealed class OriginTransferTests
{
    private static readonly ReceiverOrigin Constructed = ReceiverOrigin.Constructed;
    private static readonly ReceiverOrigin This = ReceiverOrigin.This;
    private static readonly ReceiverOrigin Unknown = ReceiverOrigin.Unknown;
    private static readonly Slot Local = (false, 0);
    private readonly Dictionary<Slot, int> _constructedStores = [];

    private BlockOrigins Apply(CilOperation operation, CilOperand? operand, ReceiverOrigin[] stack,
        (int, int)? effect = null, Dictionary<Slot, ReceiverOrigin>? stored = null, HashSet<Slot>? exposed = null,
        int storeCount = 1, bool thisHolds = true)
    {
        var state = new BlockOrigins([.. stack], stored ?? [], 7);
        new OriginTransfer(new Effects(effect), new Calls()).Apply(At(0, operation, operand), state,
            new ReceiverSlotUses(exposed ?? [], new Dictionary<Slot, int> { [Local] = storeCount }, thisHolds), _constructedStores);
        return state;
    }

    [Fact]
    public void ForgetsEverythingAtAnInstructionItDoesNotFollow() =>
        Assert.Empty(Apply(CilOperation.Nop, null, [Constructed]).Stack);

    [Fact]
    public void LoadsWhatTheBlockStoredThisOrTheSlot()
    {
        Assert.Equal([Constructed], Apply(CilOperation.LoadLocal, new CilOperand.Index(0), [], (0, 1),
            stored: new() { [Local] = Constructed }).Stack);
        Assert.Equal([This], Apply(CilOperation.LoadArgument, new CilOperand.Index(0), [], (0, 1)).Stack);
        Assert.Equal([new ReceiverOrigin(ReceiverOriginKind.Loaded, Local, 7)],
            Apply(CilOperation.LoadLocal, new CilOperand.Index(0), [], (0, 1)).Stack);
    }

    [Theory]
    [InlineData("constructed", false, true, true)]
    [InlineData("this", false, true, true)]
    [InlineData("this", false, false, false)]
    [InlineData("constructed", true, true, false)]
    [InlineData("unknown", false, true, false)]
    public void StoresAConstructedObjectOnlyToASlotNothingElseCanChange(
        string kind, bool exposed, bool thisHolds, bool constructed)
    {
        var value = kind switch { "constructed" => Constructed, "this" => This, _ => Unknown };

        var state = Apply(CilOperation.StoreLocal, new CilOperand.Index(0), [value], (1, 0),
            exposed: exposed ? [Local] : [], thisHolds: thisHolds);

        Assert.Empty(state.Stack);
        Assert.Equal(constructed ? Constructed : Unknown, state.Stored[Local]);
        Assert.Equal(constructed, _constructedStores.ContainsKey(Local));
    }

    [Fact]
    public void RecordsOnlyASlotsOneStore()
    {
        var state = Apply(CilOperation.StoreLocal, new CilOperand.Index(0), [Constructed], (1, 0), storeCount: 2);

        Assert.Equal(Constructed, state.Stored[Local]);
        Assert.Empty(_constructedStores);
    }

    [Fact]
    public void ForgetsValuesLoadedFromASlotBeforeItsStore()
    {
        var loaded = new ReceiverOrigin(ReceiverOriginKind.Loaded, (true, 0), 7);
        var other = new ReceiverOrigin(ReceiverOriginKind.Loaded, (false, 1), 7);

        var state = Apply(CilOperation.StoreArgument, new CilOperand.Index(0), [loaded, This, other, Constructed, Unknown], (1, 0));

        Assert.Equal([Unknown, Unknown, other, Constructed], state.Stack);
    }

    [Fact]
    public void CopiesTheTopOnDup() =>
        Assert.Equal([Constructed, Constructed], Apply(CilOperation.Duplicate, null, [Constructed], (1, 2)).Stack);

    [Fact]
    public void KnowsOnlyTheObjectNewobjPushes()
    {
        Assert.Equal([Constructed], Apply(CilOperation.NewObject, new CilOperand.MethodInstance(Method(Box, ".ctor")), [], (0, 1)).Stack);
        Assert.Equal([Unknown], Apply(CilOperation.NewObject, new CilOperand.MethodInstance(Method(Pair, ".ctor")), [], (0, 1)).Stack);
        Assert.Equal([Unknown], Apply(CilOperation.Add, null, [Constructed, Constructed], (2, 1)).Stack);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new OriginTransfer(null!, new Calls()));
        Assert.Throws<ArgumentNullException>(() => new OriginTransfer(new Effects(null), null!));
    }

    private sealed class Effects((int, int)? effect) : IStackEffectResolver
    {
        public (int Pops, int Pushes)? Resolve(CilInstruction instruction) => effect;
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }
}
