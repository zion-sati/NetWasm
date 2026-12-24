// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncBodyComposer : IRuntimeAsyncBodyComposer
{
    private readonly IRuntimeAsyncGuardBuilder _guards;
    private readonly IRuntimeAsyncPrologueEmitter _prologues;
    private readonly IRuntimeAsyncResumeEntryEmitter _entries;
    private readonly IRuntimeAsyncBodyRewriter _bodies;
    private readonly IRuntimeAsyncExitEmitter _exits;

    public RuntimeAsyncBodyComposer(
        IRuntimeAsyncGuardBuilder guards,
        IRuntimeAsyncPrologueEmitter prologues,
        IRuntimeAsyncResumeEntryEmitter entries,
        IRuntimeAsyncBodyRewriter bodies,
        IRuntimeAsyncExitEmitter exits)
    {
        _guards = guards ?? throw new ArgumentNullException(nameof(guards));
        _prologues = prologues ?? throw new ArgumentNullException(nameof(prologues));
        _entries = entries ?? throw new ArgumentNullException(nameof(entries));
        _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
        _exits = exits ?? throw new ArgumentNullException(nameof(exits));
    }

    public RuntimeAsyncComposedBody Compose(RuntimeAsyncRewriteRequest request)
    {
        var neverSuspends = request.Split.Suspending.IsEmpty;
        var guard = _guards.Build(request.Method, request.Locals, request.Exits, neverSuspends);
        return new(
            [
                .. _prologues.Emit(request.Locals, request.Frame, guard.TakesMode, request.Exits.TryStart),
                .. _entries.Emit(request.Locals, request.Frames, request.Frame, request.Dispatch.Routes,
                    request.Dispatch.Entries.Start),
                .. _bodies.Rewrite(request),
                .. _exits.Emit(request.Method, request.Locals, request.Exits, guard, neverSuspends),
            ],
            guard,
            request.Frame);
    }
}
