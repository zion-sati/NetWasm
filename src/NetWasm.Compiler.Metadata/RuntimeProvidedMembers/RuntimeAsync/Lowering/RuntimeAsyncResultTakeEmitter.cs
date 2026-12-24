// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncResultTakeEmitter : IRuntimeAsyncResultTakeEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;
    private readonly IRuntimeAsyncAwaitedReadEmitter _reads;

    public RuntimeAsyncResultTakeEmitter(
        Func<IRuntimeAsyncMemberResolver> members,
        IRuntimeAsyncAwaitedReadEmitter reads)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _reads = reads ?? throw new ArgumentNullException(nameof(reads));
    }

    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site)
    {
        var runtime = _members();
        var viaVirtual = site.VirtualCallOffset is not null;
        // The callee's result, or its exception, from the slots its completion filled (for a virtual call, through calls of
        // its own, which an await that keeps no request turns back into GetResult).
        if (site.DirectCallOffset is not null || viaVirtual)
        {
            var result = site.Await.Signature.ReturnSignatureType;
            return [Call(result.StackKind == CliValueKind.Void
                ? runtime.Resolve(RuntimeAsyncMember.Helper(viaVirtual ? "VirtualVoid" : "TakeVoid"))
                : runtime.Resolve(new RuntimeAsyncMember.Named(viaVirtual ? "VirtualResult" : "TakeResult", [result])))];
        }
        return site.IsAwaiter ? [] : _reads.Emit(site, "GetResult");
    }
}
