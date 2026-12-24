// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncSubscriptionEmitter : IRuntimeAsyncSubscriptionEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;

    public RuntimeAsyncSubscriptionEmitter(Func<IRuntimeAsyncMemberResolver> members)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
    }

    // A value task's subscription reads it through its address, as its other reads do (IRuntimeAsyncAwaitedReadEmitter); a
    // task awaited through ConfigureAwait(false) subscribes to continue wherever it completes.
    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, CilBodyLocal frame)
    {
        var runtime = _members();
        var direct = site.DirectCallOffset is not null;
        var viaVirtual = site.VirtualCallOffset is not null;
        var task = site.Temporary.Type;
        var leafValueTask = !direct && !viaVirtual && !site.IsAwaiter && RuntimeAsyncTypes.IsValueTask(task);
        var leafSuspension = (leafValueTask ? "SuspendOnAt" : "SuspendOn") + (site.ContinuesAnywhere ? "Anywhere" : "");
        return
        [
            .. direct ? Array.Empty<CilBodyElement>() : [leafValueTask ? Address(site.Temporary) : Load(site.Temporary)],
            Load(frame),
            Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(site.Number)),
            Call(direct
                ? runtime.Resolve(RuntimeAsyncMember.Helper(site.ContinuesAnywhere ? "SuspendDirectAnywhere" : "SuspendDirect"))
                : viaVirtual
                ? runtime.Resolve(new RuntimeAsyncMember.ForAwaited(
                    site.ContinuesAnywhere ? "SuspendVirtualAnywhere" : "SuspendVirtual", task))
                : site.IsAwaiter
                    ? runtime.Resolve(new RuntimeAsyncMember.Named(
                        site.Await.Definition.Name == "UnsafeAwaitAwaiter" ? "SuspendOnAwaiter" : "SuspendOnNotify", [site.Awaited]))
                    : runtime.Resolve(new RuntimeAsyncMember.ForAwaited(leafSuspension, task))),
        ];
    }
}
