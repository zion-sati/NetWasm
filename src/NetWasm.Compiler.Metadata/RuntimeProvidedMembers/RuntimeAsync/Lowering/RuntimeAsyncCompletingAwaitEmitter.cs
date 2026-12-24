// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncCompletingAwaitEmitter : IRuntimeAsyncCompletingAwaitEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;

    public RuntimeAsyncCompletingAwaitEmitter(Func<IRuntimeAsyncMemberResolver> members)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
    }

    // The call left its result in the slot (a direct call returns no task), so the await drops what the call returned and
    // takes the result, or the callee's exception, at once; a callee that returns its reference result as the call's value
    // hands it to TakeReturned instead.
    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, int? source)
    {
        var runtime = _members();
        var result = site.Await.Signature.ReturnSignatureType;
        if (site.TakesReturned)
        {
            return [Call(runtime.Resolve(new RuntimeAsyncMember.Named("TakeReturned", [result]))) with { Source = source }];
        }
        return
        [
            Op(CilOperation.Pop) with { Source = source },
            Call(result.StackKind == CliValueKind.Void
                ? runtime.Resolve(RuntimeAsyncMember.Helper("TakeVoid"))
                : runtime.Resolve(new RuntimeAsyncMember.Named("TakeResult", [result]))),
        ];
    }
}
