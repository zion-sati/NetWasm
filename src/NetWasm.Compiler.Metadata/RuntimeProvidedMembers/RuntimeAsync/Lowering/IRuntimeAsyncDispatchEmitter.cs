// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncDispatchEmitter
{
    // A branch to the target of the resume state's await, for the states dispatched here, in order, each with where it goes.
    ImmutableArray<CilBodyElement> Emit(
        CilBodyLocal state, IReadOnlyList<(int State, CilBodyLabel Target)> targets, CilBodyLabel next);
}
