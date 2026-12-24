// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncExitEmitter : IRuntimeAsyncExitEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;
    private readonly IRuntimeAsyncContextRestoreEmitter _restores;
    private readonly IRuntimeAsyncSuspensionReturnEmitter _returns;
    private readonly IReturnedResultChecker _returned;

    public RuntimeAsyncExitEmitter(
        Func<IRuntimeAsyncMemberResolver> members,
        IRuntimeAsyncContextRestoreEmitter restores,
        IRuntimeAsyncSuspensionReturnEmitter returns,
        IReturnedResultChecker returned)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _restores = restores ?? throw new ArgumentNullException(nameof(restores));
        _returns = returns ?? throw new ArgumentNullException(nameof(returns));
        _returned = returned ?? throw new ArgumentNullException(nameof(returned));
    }

    public ImmutableArray<CilBodyElement> Emit(
        RuntimeAsyncMethod method,
        RuntimeAsyncLocals locals,
        RuntimeAsyncExits exits,
        RuntimeAsyncGuard guard,
        bool neverSuspends)
    {
        var runtime = _members();
        var overrides = method.Lowered.Definition.IsVirtual;
        var elements = new List<CilBodyElement>();
        elements.AddRange([.. guard.Catch, Mark(exits.Completion), .. _restores.Emit(locals, "RestoreContexts")]);
        if (locals.Result is not null) elements.Add(Load(locals.Result));
        elements.AddRange([
            Load(locals.Mode),
            Call(_returned.Check(method.Lowered)
                ? runtime.Resolve(new RuntimeAsyncMember.Named("CompleteReturning", [method.Result!]))
                : RuntimeAsyncCompletions.Resolve(runtime, overrides ? "VirtualComplete" : "Complete", method.Shape,
                    method.Result)),
            Op(CilOperation.Return),
        ]);
        // The catch's resumed path, once it has recorded its fault, leaves through the suspension exit: a body its entry
        // guards has no catch, and no other code leaves through it.
        if (!neverSuspends && guard.Region is not null)
            elements.AddRange([Mark(exits.Suspension), .. _returns.Emit(method, locals, Op(CilOperation.Return))]);
        elements.AddRange(guard.FaultExit);
        return [.. elements];
    }
}
