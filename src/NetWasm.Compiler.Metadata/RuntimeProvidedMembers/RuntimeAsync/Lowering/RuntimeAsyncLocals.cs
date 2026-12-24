// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// The locals a lowered body adds, apart from its awaits' own, and the field that says whether the program has changed an
// ambient context.
internal sealed record RuntimeAsyncLocals(
    CilBodyLocal Mode,
    CilBodyLocal Direct,
    CilOperand.FieldInstance ContextsChanged,
    CilBodyLocal Execution,
    CilBodyLocal Token,
    CilBodyLocal Synchronization,
    CilBodyLocal Returned,
    CilBodyLocal State,
    CilBodyLocal Suspending,
    CilBodyLocal Exception,
    CilBodyLocal Faulted,
    CilBodyLocal? Result)
{
    // Skips to the label unless the program has changed an ambient context.
    public ImmutableArray<CilBodyElement> UnlessContextsChanged(CilBodyLabel skip) =>
        [Op(CilOperation.LoadStaticField, ContextsChanged), Branch(CilOperation.BranchIfFalse, skip)];
}
