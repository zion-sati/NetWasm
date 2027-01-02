// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

// Lowers a runtime-async method (MethodImplOptions.Async, from Roslyn's runtime-async=on) onto CoreLib's RuntimeAsync.
// Upstream's JIT does this transformation (dotnet/runtime v11.0.0, src/coreclr/jit/async.cpp), suspending into a
// Continuation per suspension and resuming through its ResumeInfo; NetWasm rewrites the CIL instead, onto a frame per
// activation that resumes through a delegate to the method, with the semantics of upstream's AsyncHelpers.CoreCLR.cs.
// The method keeps its signature and runs as:
//   mode = TakeCallMode(); contexts = CaptureContexts()
//   try {
//       if (mode == Resumed) { frame = TakeResumingFrame(); restore the arguments and locals; dispatch on its state }
//       the body, where each AsyncHelpers await becomes: if not completed { save into the activation's frame (made at
//       its first suspension, then reused); subscribe; push the frame; leave to the suspension exit } resume_k: take
//       back what was saved; continue; and each ret leaves to the completion exit. An await
//       of the task a statically bound call of a lowered method has just returned calls that method directly, as
//       desktop's JIT does: CallDirect(); call; if the callee suspended { save and push the frame; leave } resume_k:
//       TakeResult(), with no task made for the call and the callee's exception thrown at the await
//   } catch (Exception e) { RestoreContexts; a Normal call returns a faulted task; the others rethrow }
//   completion exit: RestoreContexts; Complete(result, mode)
//   suspension exit: returned = Suspended(mode); RestoreContextsOnSuspension; returned
// A call that is not a resumption so leaves its caller's ExecutionContext and SynchronizationContext as it found them,
// as upstream's runtime async does (CoreLib's RuntimeAsync carries each frame's context across the suspension). Each
// capture and restore is guarded by AmbientContextChanges.Made, which only a program that changes a context writes, so
// in every other program they fold away with the guard.
// The dispatch reaches a resume point through the head of each loop (where control enters it, CilLoopHeads) and the
// start of each protected block that contains it, outermost first, so the control flow stays reducible and a protected
// block is entered at its start; a suspension leaves its protected blocks without running their finally handlers. The
// values under an awaited one on the evaluation stack are spilled to locals of their types across it. A suspension
// keeps only the arguments and locals live after it (CilLiveness), restored where it resumes, each in a field of its own
// type in the frame, which the method's suspensions share by type (RuntimeAsyncFrameSlots); a slot that can hold a reference is
// cleared once read. Awaits inside a handler, and a reference or an untyped value on the stack across an await are
// named (NW1001) rather than lowered.
internal sealed class RuntimeAsyncBodyBuilder : IRuntimeAsyncBodyBuilder
{
    private readonly IRuntimeAsyncMethodReader _methods;
    private readonly IRuntimeAsyncSitePlanner _sites;
    private readonly IRuntimeAsyncLocalBuilder _locals;
    private readonly IRuntimeAsyncFrameSlotBuilder _frames;
    private readonly IRuntimeAsyncDispatchPlanner _dispatch;
    private readonly IRuntimeAsyncCallOffsetFinder _calls;
    private readonly IRuntimeAsyncBodyComposer _composer;
    private readonly IRuntimeAsyncDraftAssembler _drafts;
    private readonly ICilBodyLayout _layout;
    private readonly IRuntimeAsyncSuspensionDescriber _suspensions;

    public RuntimeAsyncBodyBuilder(
        IRuntimeAsyncMethodReader methods,
        IRuntimeAsyncSitePlanner sites,
        IRuntimeAsyncLocalBuilder locals,
        IRuntimeAsyncFrameSlotBuilder frames,
        IRuntimeAsyncDispatchPlanner dispatch,
        IRuntimeAsyncCallOffsetFinder calls,
        IRuntimeAsyncBodyComposer composer,
        IRuntimeAsyncDraftAssembler drafts,
        ICilBodyLayout layout,
        IRuntimeAsyncSuspensionDescriber suspensions)
    {
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
        _sites = sites ?? throw new ArgumentNullException(nameof(sites));
        _locals = locals ?? throw new ArgumentNullException(nameof(locals));
        _frames = frames ?? throw new ArgumentNullException(nameof(frames));
        _dispatch = dispatch ?? throw new ArgumentNullException(nameof(dispatch));
        _calls = calls ?? throw new ArgumentNullException(nameof(calls));
        _composer = composer ?? throw new ArgumentNullException(nameof(composer));
        _drafts = drafts ?? throw new ArgumentNullException(nameof(drafts));
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
        _suspensions = suspensions ?? throw new ArgumentNullException(nameof(suspensions));
    }

    public CilMethodBody Build(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        var lowered = _methods.Read(method);
        var plan = _sites.Plan(lowered, body);
        var sites = plan.Split.Suspending;
        var locals = _locals.Build(lowered);
        // Every suspension of an activation saves into one frame, typed for what its suspensions keep.
        var frames = sites.IsEmpty
            ? null
            : _frames.Build(sites, ReferenceEquals(lowered.Resumes, lowered.Lowered) ? lowered.Parameters : [],
                lowered.ReturnType);
        var dispatch = _dispatch.Plan(body, sites, plan.Reading.Labels);
        var composed = _composer.Compose(new RuntimeAsyncRewriteRequest(
            body,
            plan.Reading,
            lowered,
            locals,
            new RuntimeAsyncExits(),
            plan.Split,
            sites.ToDictionary(site => site.Offset),
            frames,
            frames is null ? null : new CilBodyLocal(frames.Type),
            _calls.Find(body, plan.Split),
            dispatch));
        var draft = _drafts.Assemble(plan.Reading.Draft, locals, plan.Locals, composed, dispatch.Entries.RunStarts);
        var laid = _layout.Lay(draft, method, body.MaxStack + 6);
        return frames is null ? laid : laid with { SuspensionPoints = _suspensions.Describe(body, plan, frames) };
    }
}
