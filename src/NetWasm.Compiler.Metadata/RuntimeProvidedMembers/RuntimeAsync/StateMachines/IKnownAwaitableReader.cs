// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IKnownAwaitableReader
{
    // The task, value task or configured one whose awaiter the suspension awaits, or null for any other awaiter.
    // `temporaries` are the locals only ever stored and addressed right after; `fieldsStay` as in
    // IStateMachineAwaitRewriter.
    KnownAwaitable? Read(ImmutableArray<CilInstruction> instructions, AwaitSuspension suspension, bool[] temporaries, bool fieldsStay);
}
