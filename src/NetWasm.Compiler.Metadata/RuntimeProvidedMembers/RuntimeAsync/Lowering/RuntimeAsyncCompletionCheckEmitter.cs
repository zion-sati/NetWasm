// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncCompletionCheckEmitter : IRuntimeAsyncCompletionCheckEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;
    private readonly IRuntimeAsyncAwaitedReadEmitter _reads;

    public RuntimeAsyncCompletionCheckEmitter(
        Func<IRuntimeAsyncMemberResolver> members,
        IRuntimeAsyncAwaitedReadEmitter reads)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _reads = reads ?? throw new ArgumentNullException(nameof(reads));
    }

    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, CilBodyLabel done)
    {
        var runtime = _members();
        // A direct callee returns no task; if it suspended, its frames are pushed and the caller follows them.
        if (site.DirectCallOffset is not null)
        {
            return [Call(runtime.Resolve(RuntimeAsyncMember.Helper("IsSuspending"))), Branch(CilOperation.BranchIfFalse, done)];
        }
        // Done when the override that took the call completed, or when the task of one that did not has.
        if (site.VirtualCallOffset is not null)
        {
            return
            [
                Address(site.Temporary),
                Call(runtime.Resolve(new RuntimeAsyncMember.ForAwaited("VirtualDone", site.Temporary.Type))),
                Branch(CilOperation.BranchIfTrue, done),
            ];
        }
        return site.IsAwaiter ? [] : [.. _reads.Emit(site, "IsCompleted"), Branch(CilOperation.BranchIfTrue, done)];
    }
}
