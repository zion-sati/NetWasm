// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncResumeEntryEmitter : IRuntimeAsyncResumeEntryEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;
    private readonly IRuntimeAsyncDispatchEmitter _dispatch;

    public RuntimeAsyncResumeEntryEmitter(
        Func<IRuntimeAsyncMemberResolver> members,
        IRuntimeAsyncDispatchEmitter dispatch)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _dispatch = dispatch ?? throw new ArgumentNullException(nameof(dispatch));
    }

    private const int ResumedMode = 2;

    public ImmutableArray<CilBodyElement> Emit(
        RuntimeAsyncLocals locals,
        RuntimeAsyncFrameSlots? frames,
        CilBodyLocal? frame,
        RuntimeAsyncRoutes routes,
        CilBodyLabel start)
    {
        // Never resumed: the body starts here.
        if (frames is null || frame is null) return [Branch(CilOperation.Branch, start)];
        var runtime = _members();
        return
        [
            Load(locals.Mode),
            Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(ResumedMode)),
            Branch(CilOperation.BranchIfNotEqual, start),
            Call(runtime.Resolve(new RuntimeAsyncMember.Named("TakeResumingFrame", [frames.Type]))),
            Store(frame),
            Load(frame),
            Call(runtime.Resolve(RuntimeAsyncMember.Helper("State"))),
            Store(locals.State),
            .. _dispatch.Emit(locals.State, routes.AtStart(), start),
        ];
    }
}
