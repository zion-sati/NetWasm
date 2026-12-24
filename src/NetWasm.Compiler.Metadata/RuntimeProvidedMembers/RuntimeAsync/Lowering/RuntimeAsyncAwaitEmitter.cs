// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncAwaitEmitter : IRuntimeAsyncAwaitEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;
    private readonly IRuntimeAsyncCompletionCheckEmitter _checks;
    private readonly IRuntimeAsyncFrameCreationEmitter _creations;
    private readonly IRuntimeAsyncFrameSaveEmitter _saves;
    private readonly IRuntimeAsyncSubscriptionEmitter _subscriptions;
    private readonly IRuntimeAsyncFrameRestoreEmitter _restores;
    private readonly IRuntimeAsyncResultTakeEmitter _takes;

    public RuntimeAsyncAwaitEmitter(
        Func<IRuntimeAsyncMemberResolver> members,
        IRuntimeAsyncCompletionCheckEmitter checks,
        IRuntimeAsyncFrameCreationEmitter creations,
        IRuntimeAsyncFrameSaveEmitter saves,
        IRuntimeAsyncSubscriptionEmitter subscriptions,
        IRuntimeAsyncFrameRestoreEmitter restores,
        IRuntimeAsyncResultTakeEmitter takes)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _checks = checks ?? throw new ArgumentNullException(nameof(checks));
        _creations = creations ?? throw new ArgumentNullException(nameof(creations));
        _saves = saves ?? throw new ArgumentNullException(nameof(saves));
        _subscriptions = subscriptions ?? throw new ArgumentNullException(nameof(subscriptions));
        _restores = restores ?? throw new ArgumentNullException(nameof(restores));
        _takes = takes ?? throw new ArgumentNullException(nameof(takes));
    }

    // If it cannot complete at once, save the frame, subscribe to what it awaits, push the frame and return; resumption
    // continues where a completed await would. `suspending` is set first, so the handlers of the protected blocks around the
    // await skip a throw from any of that, as on desktop, where it runs outside them. Where the compile moves suspension
    // paths (RuntimeAsyncLowering.MarksSuspendPaths), a path outside a loop starts with RuntimeAsync.SuspendPath, where the
    // compiler moves it out of the method; inside one it stays (the selector's stage 1: outlining from a loop's body costs
    // the loop's register assignment).
    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncAwaitRequest request)
    {
        var runtime = _members();
        var site = request.Site;
        var locals = request.Locals;
        var done = new CilBodyLabel();
        var sequence = new List<CilBodyElement> { Store(site.Temporary) with { Source = request.Source } };
        sequence.AddRange(site.Spills.Reverse().Select(spill => Store(spill)));
        sequence.AddRange(_checks.Emit(site, done));
        sequence.AddRange([Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Store(locals.Suspending)]);
        if (request.Outlined) sequence.Add(Call(runtime.Resolve(RuntimeAsyncMember.Helper("SuspendPath"))));
        sequence.AddRange(_creations.Emit(request.Frame, request.Frames, request.Method.Resumes));
        sequence.AddRange(_saves.Emit(site, request.Frames, request.Frame));
        sequence.AddRange(_subscriptions.Emit(site, request.Frame));
        sequence.AddRange(request.SuspensionReturn);
        sequence.Add(Mark(site.Resume));
        // Resumed here: what this suspension kept comes back from the frame.
        sequence.AddRange(_restores.Emit(site, request.Frames, request.Frame));
        // The activation is no longer being resumed: the state clears before anything here can throw. An exception the
        // await rethrows goes on in a handler of the method's own, and the protected blocks and loops it enters from
        // there dispatch on a nonzero state to an await inside them, which would resume one that never suspended.
        sequence.AddRange([Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Store(locals.State)]);
        if (site.VirtualCallOffset is not null)
        {
            // An override that did not take the call left its result in its task: it goes to the slot now, or its
            // exception is thrown.
            sequence.AddRange([
                Address(site.Temporary),
                Call(runtime.Resolve(new RuntimeAsyncMember.ForAwaited("VirtualResumed", site.Temporary.Type))),
            ]);
        }
        sequence.Add(Mark(done));
        sequence.AddRange(site.Spills.Select(spill => Load(spill)));
        sequence.AddRange(_takes.Emit(site));
        return [.. sequence];
    }
}
