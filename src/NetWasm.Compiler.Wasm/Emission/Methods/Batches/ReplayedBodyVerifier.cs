// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

internal sealed class ReplayedBodyVerifier(ISingleBodyEmitter bodies) : IReplayedBodyVerifier
{
    private readonly ISingleBodyEmitter _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public void Verify(ManagedBodyWorker worker, int index, ManagedBodySource source, ManagedBodyEmission emitted)
    {
        ArgumentNullException.ThrowIfNull(worker);
        if (worker.Replay is not { Worker: var replay, Units: var units }) return;
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(emitted);
        byte[] replayed;
        replay.Logger.BeginMethod(index);
        try
        {
            replayed = _bodies.Emit(replay, source, units.Target, units.Indices).Function.Body;
        }
        catch (UnitReplayMissException miss)
        {
            // A query the answers do not hold only means the method cannot be replayed.
            units.Missed(miss);
            return;
        }
        finally
        {
            replay.Logger.EndMethod();
        }
        var body = emitted.Function.Body;
        if (!replayed.AsSpan().SequenceEqual(body))
            throw new InvalidOperationException(
                $"Replaying {source.Identity.CanonicalName} against the last compile gave a body that differs from " +
                $"emission at byte {replayed.AsSpan().CommonPrefixLength(body)}.");
        units.Replayed();
    }
}
