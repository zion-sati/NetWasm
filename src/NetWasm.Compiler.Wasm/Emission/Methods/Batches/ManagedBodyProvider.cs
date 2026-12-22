// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

internal sealed class ManagedBodyProvider(
    IRecordedBodyEmitter bodies,
    IReplayedBodyVerifier replays,
    IRestoredBodyVerifier restorations) : IManagedBodyProvider
{
    private readonly IRecordedBodyEmitter _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IReplayedBodyVerifier _replays = replays ?? throw new ArgumentNullException(nameof(replays));
    private readonly IRestoredBodyVerifier _restorations =
        restorations ?? throw new ArgumentNullException(nameof(restorations));

    public ManagedBodyEmission Provide(ManagedBodyWorker worker, int index, ManagedBodySource source,
        InstructionModuleTarget target, IFunctionIndexResolver indices)
    {
        ArgumentNullException.ThrowIfNull(worker);
        ArgumentNullException.ThrowIfNull(source);
        var identity = source.Identity.CanonicalName;
        var restored = worker.Restorer?.Restore(identity, source.RecordIdentity, source.Method, source.Roots, target);
        if (restored is not null && !worker.VerifiesUnits) return restored;
        var emitted = _bodies.Emit(worker, source, target, indices);
        _replays.Verify(worker, index, source, emitted);
        if (restored is null) return emitted;
        _restorations.Verify(identity, restored, emitted);
        return restored;
    }
}
