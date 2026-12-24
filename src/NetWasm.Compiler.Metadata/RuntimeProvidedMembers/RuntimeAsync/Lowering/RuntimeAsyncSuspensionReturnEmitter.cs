// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncSuspensionReturnEmitter : IRuntimeAsyncSuspensionReturnEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;
    private readonly IRuntimeAsyncContextRestoreEmitter _restores;

    public RuntimeAsyncSuspensionReturnEmitter(
        Func<IRuntimeAsyncMemberResolver> members,
        IRuntimeAsyncContextRestoreEmitter restores)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _restores = restores ?? throw new ArgumentNullException(nameof(restores));
    }

    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncMethod method, RuntimeAsyncLocals locals, CilBodyElement leave) =>
    [
        Load(locals.Mode),
        Call(RuntimeAsyncCompletions.Resolve(_members(),
            method.Lowered.Definition.IsVirtual ? "VirtualSuspended" : "Suspended", method.Shape, method.Result)),
        Store(locals.Returned),
        .. _restores.Emit(locals, "RestoreContextsOnSuspension"),
        Load(locals.Returned),
        leave,
    ];
}
