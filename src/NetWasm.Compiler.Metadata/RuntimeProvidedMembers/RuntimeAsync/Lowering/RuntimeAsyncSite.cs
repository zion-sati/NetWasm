// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// An await that may suspend or completes at once: the values under the awaited one on the evaluation stack (bottom
// first) are spilled across it. Direct is the lowered method whose call the await follows at once, which the caller then
// calls directly: its result comes through the result slot, and no Task is made for the call.
internal sealed record RuntimeAsyncSite(int Number, int Offset, MethodInstanceModel Await, CliTypeIdentity Awaited,
    bool IsAwaiter, ImmutableArray<CliTypeIdentity> SpillTypes)
{
    public int? DirectCallOffset { get; init; }

    // A direct await of a callee that passes its reference result as the call's value (IReturnedResultChecker).
    public bool TakesReturned { get; init; }

    // An await fused with its ConfigureAwait (a direct call's, a virtual call's or a leaf's): the constant and the
    // ConfigureAwait call (and a value task's local store and address), which the await drops, whether the constant is
    // false (the frame or subscription then continues without its SynchronizationContext), and the task type, which the
    // await then finds on the stack.
    public ImmutableArray<int> DroppedOffsets { get; init; } = [];

    // A virtual or interface call whose task the await takes at once: the call asks whichever override runs to take it
    // directly (CallDirectVirtual); the await then takes the direct path or the task's (VirtualDone).
    public int? VirtualCallOffset { get; init; }

    public bool ContinuesAnywhere { get; init; }

    public CliTypeIdentity? FusedTask { get; init; }

    // What a suspension here keeps: the arguments and locals live after it, and the await's own values.
    public ImmutableArray<RuntimeAsyncSavedValue> Saved { get; init; } = [];

    public CilBodyLocal Temporary { get; init; } = null!;

    public ImmutableArray<CilBodyLocal> Spills { get; init; } = [];

    public CilBodyLabel Resume { get; } = new();
}

// A value a suspension keeps: an argument (by its index, this counted) or a local of the lowered body.
internal sealed record RuntimeAsyncSavedValue(CliTypeIdentity Type, int? Argument, CilBodyLocal? Local);
