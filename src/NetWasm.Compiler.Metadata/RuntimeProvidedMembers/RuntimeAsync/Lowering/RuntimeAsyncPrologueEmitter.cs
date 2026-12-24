// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncPrologueEmitter : IRuntimeAsyncPrologueEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;

    public RuntimeAsyncPrologueEmitter(Func<IRuntimeAsyncMemberResolver> members)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
    }

    public ImmutableArray<CilBodyElement> Emit(
        RuntimeAsyncLocals locals,
        CilBodyLocal? frame,
        ImmutableArray<CilBodyElement> takesMode,
        CilBodyLabel tryStart)
    {
        var runtime = _members();
        var captured = new CilBodyLabel();
        return
        [
            .. frame is null ? [] : new[] { Op(CilOperation.LoadNull), Store(frame) },
            Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Store(locals.State),
            Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Store(locals.Suspending),
            .. takesMode,
            .. locals.UnlessContextsChanged(captured),
            Call(runtime.Resolve(RuntimeAsyncMember.Helper("CaptureExecution"))),
            Store(locals.Execution),
            Call(runtime.Resolve(RuntimeAsyncMember.Helper("CapturedToken"))),
            Store(locals.Token),
            Call(runtime.Resolve(RuntimeAsyncMember.Helper("CaptureSynchronization"))),
            Store(locals.Synchronization),
            // The guard's target stays outside the protected block, which is entered at its start.
            Mark(captured),
            Op(CilOperation.Nop),
            Mark(tryStart),
        ];
    }
}
