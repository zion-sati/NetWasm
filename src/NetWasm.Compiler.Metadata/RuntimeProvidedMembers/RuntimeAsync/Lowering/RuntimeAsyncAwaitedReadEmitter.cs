// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncAwaitedReadEmitter : IRuntimeAsyncAwaitedReadEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;

    public RuntimeAsyncAwaitedReadEmitter(Func<IRuntimeAsyncMemberResolver> members)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
    }

    // Of the temporary, which holds the task itself where the await fused its ConfigureAwait (ConfiguredCallFinder). A value
    // task, or a configured one, is read through its address: passed by value, each read copied the struct into the helper's
    // parameter, whose fields the inlined helper then read in memory, and those whole copies kept every copy of the value
    // task in the value frame.
    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, string name)
    {
        var runtime = _members();
        var awaited = site.Temporary.Type;
        return RuntimeAsyncTypes.IsValueTaskShape(awaited)
            ? [Address(site.Temporary), Call(runtime.Resolve(new RuntimeAsyncMember.ForAwaited(name + "At", awaited)))]
            : [Load(site.Temporary), Call(runtime.Resolve(new RuntimeAsyncMember.ForAwaited(name, awaited)))];
    }
}
