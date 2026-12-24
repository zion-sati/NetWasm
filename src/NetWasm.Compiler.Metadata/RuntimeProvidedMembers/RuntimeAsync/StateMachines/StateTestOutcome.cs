// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// What a test of the state does for every value it can hold: never taken, always taken (to Target), or either.
internal readonly record struct StateTestOutcome(bool Taken, bool Mixed, CilOperand? Target)
{
    public static StateTestOutcome Never => new(false, false, null);

    public static StateTestOutcome Either => new(false, true, null);

    public static StateTestOutcome Always(CilOperand target) => new(true, false, target);
}
