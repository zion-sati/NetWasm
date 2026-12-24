// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncGuardBuilder : IRuntimeAsyncGuardBuilder
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;
    private readonly IRuntimeAsyncActivationGuardSelector _guards;
    private readonly IRuntimeAsyncContextRestoreEmitter _restores;

    public RuntimeAsyncGuardBuilder(
        Func<IRuntimeAsyncMemberResolver> members,
        IRuntimeAsyncActivationGuardSelector guards,
        IRuntimeAsyncContextRestoreEmitter restores)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _guards = guards ?? throw new ArgumentNullException(nameof(guards));
        _restores = restores ?? throw new ArgumentNullException(nameof(restores));
    }

    public RuntimeAsyncGuard Build(
        RuntimeAsyncMethod method, RuntimeAsyncLocals locals, RuntimeAsyncExits exits, bool neverSuspends)
    {
        var runtime = _members();
        var definition = method.Lowered.Definition;
        // A method written as runtime async, called directly (Direct or DirectVirtual, the odd modes), gives its exception
        // to its caller as desktop's does, with no handler of its own in the first pass: its catch, which then only puts the
        // caller's state back and rethrows, is passed by while `direct` is set. A rewritten state machine's catch stands
        // for the one its MoveNext had, so it stays a handler, as desktop's machine is one. An async iterator's
        // MoveNextAsync keeps its MoveNext's own catch, which is the handler, so its outer one is passed by too, unless the
        // program changes an ambient context: the caller's filters then run after its restore, as they do after desktop's
        // MoveNext has returned.
        var iterator = definition is { AsyncIteratorMoveNext: not null } or { AsyncIteratorDisposeOf: not null };
        var passThrough = iterator ||
            definition is { StateMachineMoveNext: null, AsyncIteratorMoveNext: null, AsyncIteratorDisposeOf: null };
        return _guards.Select(method.Method).Guard(new RuntimeAsyncGuardRequest(
            method.Lowered,
            method.Method,
            locals.Mode,
            locals.Direct,
            passThrough,
            iterator,
            locals.ContextsChanged,
            exits.TryStart,
            runtime.Exception.Key,
            CliTypeIdentity.FromDefinition(runtime.Exception),
            new RuntimeAsyncCatchShape(
                exits.Handler,
                exits.HandlerEnd,
                locals.Exception,
                locals.Mode,
                [.. _restores.Emit(locals, "RestoreContexts")],
                null,
                neverSuspends ? null : exits.Suspension,
                RuntimeAsyncCompletions.Resolve(runtime, "Faulted", method.Shape, method.Result),
                locals.Faulted,
                exits.Fault)));
    }
}
