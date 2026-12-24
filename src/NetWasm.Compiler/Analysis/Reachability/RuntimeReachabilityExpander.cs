// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Analysis.Reachability;

internal sealed class RuntimeReachabilityExpander(
    ISharedObjectDispatchExpander sharedObjectDispatch,
    IDelegateExceptionExpander delegateExceptions,
    IIntrinsicTypeRootGrower rootGrower,
    IIntrinsicTypeRootVerifier rootVerifier,
    IIntrinsicTypeRootApplier rootApplier,
    ISharedArrayRooter sharedArrays,
    IDelegateAdapterExpander delegateAdapters,
    IAnalysisStepRecorder steps,
    bool verifies) : IRuntimeReachabilityExpander
{
    private readonly ISharedObjectDispatchExpander _sharedObjectDispatch = sharedObjectDispatch ??
        throw new ArgumentNullException(nameof(sharedObjectDispatch));
    private readonly IDelegateExceptionExpander _delegateExceptions = delegateExceptions ??
        throw new ArgumentNullException(nameof(delegateExceptions));
    private readonly IIntrinsicTypeRootGrower _rootGrower = rootGrower ?? throw new ArgumentNullException(nameof(rootGrower));
    private readonly IIntrinsicTypeRootVerifier _rootVerifier = rootVerifier ??
        throw new ArgumentNullException(nameof(rootVerifier));
    private readonly IIntrinsicTypeRootApplier _rootApplier = rootApplier ?? throw new ArgumentNullException(nameof(rootApplier));
    private readonly ISharedArrayRooter _sharedArrays = sharedArrays ?? throw new ArgumentNullException(nameof(sharedArrays));
    private readonly IDelegateAdapterExpander _delegateAdapters = delegateAdapters ??
        throw new ArgumentNullException(nameof(delegateAdapters));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public void Expand(ReachabilitySession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _steps.Record("shared object dispatch", () => _sharedObjectDispatch.Expand(session));
        _delegateExceptions.Expand(session);
        // The roots a closure has planned grow with it: each expansion plans what its new methods, types, handle seeds
        // and allocated types add, and applies only that, as applying a root again changes nothing.
        var known = session.IntrinsicTypeRoots ??= new RuntimeIntrinsicTypeRoots();
        var intrinsicRoots = _steps.Record("intrinsic type root plan", () => _rootGrower.Grow(session, known));
        if (verifies)
        {
            _rootVerifier.Verify(session, known.Plan);
        }
        _steps.Record("intrinsic type roots", () =>
        {
            _rootApplier.Apply(session, intrinsicRoots);
            // The shared arrays follow every allocated type the closure's plans have given.
            _sharedArrays.Root(session, known.AllocatedTypes);
        });
        _steps.Record("object array delegate adapters", () => _delegateAdapters.Expand(session));
    }
}
