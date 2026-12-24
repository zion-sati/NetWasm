// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Inlining;

internal interface IManagedInliningResolver
{
    ManagedInliningPlan? Resolve(ManagedInliningRequest request);
}

internal sealed record ManagedInliningRequest(
    MethodInstanceModel Caller,
    CilInstruction Call)
{
    // The fusion planner chose the call (IFusionPlanner), so its callee's size does not matter.
    public bool Planned { get; init; }

    // The call came from a callee inlined in an earlier round.
    public bool Nested { get; init; }

    // A round past the general depth, which takes only small callees that do not allocate.
    public bool SmallOnly { get; init; }

    // A backward branch of the caller spans the call, so it runs repeatedly.
    public bool InLoop { get; init; }

    // The call's result is the condition of a backward branch right after it, which goes round the loop again when it
    // is true, as the call of a foreach's MoveNext is.
    public bool ConditionsLoop { get; init; }

    // The positions, among the callee's parameters, of the arguments that are the address of one of the caller's
    // locals or arguments, which the caller keeps in memory while the callee is a call, and in registers once it is
    // inlined.
    public ImmutableHashSet<int> LocalAddressArguments { get; init; } = [];

    // The calls whose receiver is the address of the same local as this call's, where the body takes that local's
    // address for nothing else (ReceiverAddressedLocalFinder); null where the receiver is not such a local's.
    public LocalReceiverCalls? ReceiverCalls { get; init; }
}

internal sealed record ManagedInliningPlan(
    MethodInstanceModel Method,
    CilMethodBody Body)
{
    public StackDictionary
        InstructionEntryStacks
    { get; init; } =
        StackDictionary.Empty;

    // The bytes of the callee's IL that specialization left (ManagedInliningResolver.RemainingILBytes), the size .NET's
    // JIT weighs a callee by.
    public required int ILBytes { get; init; }

    // The instructions of the body that are not nops.
    public int Instructions { get; } = Body.NonNopInstructionCount;
}
