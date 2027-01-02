// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

internal sealed class RecordedBodyEmitter(ISingleBodyEmitter bodies) : IRecordedBodyEmitter
{
    private readonly ISingleBodyEmitter _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public ManagedBodyEmission Emit(ManagedBodyWorker worker, ManagedBodySource source, InstructionModuleTarget target,
        IFunctionIndexResolver indices)
    {
        ArgumentNullException.ThrowIfNull(worker);
        if (worker.Recording is not { } recording)
            return _bodies.Emit(worker, source, target, indices);
        var log = recording.Dependencies;
        // The method is emitted against views of the target and the function indices that record what it looks up.
        log.Begin();
        recording.Integers.Begin();
        recording.Orders.Begin();
        var emission = _bodies.Emit(worker, source, UnitTargetViews.Recording(target, log),
            UnitTargetViews.Recording(indices, log));
        return emission with { Dependencies = log.End(), Numbers = new(recording.Integers.Count, recording.Integers.Numbers, recording.Orders.Orders) };
    }
}
