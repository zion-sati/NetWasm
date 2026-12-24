// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class ManagedBodyBatchEmitterFactory(
    IManagedLayoutForkSource forks,
    int workerCount,
    IManagedBodyWorkerFactory workers,
    ILargeStackWorkRunner threads) : IManagedBodyBatchEmitterFactory
{
    public IManagedBodyBatchEmitter Create()
    {
        var forkSet = forks.Create(workerCount);
        // Each worker composes its own services; they are built side by side. If any fails,
        // the others are disposed and the first failure in worker order is thrown.
        var built = new ManagedBodyWorker?[forkSet.Workers.Length];
        var failures = new System.Runtime.ExceptionServices.ExceptionDispatchInfo?[built.Length];
        void Build(int index)
        {
            try
            {
                built[index] = workers.Create(forkSet.Workers[index]);
            }
#pragma warning disable CA1031 // Rethrown below, in worker order.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                failures[index] = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception);
            }
        }
        // One worker is built on the calling thread, as hosts without threads require.
        if (built.Length == 1)
            Build(0);
        else
            threads.Run(built.Length, Build);
        if (Array.Find(failures, failure => failure is not null) is { } first)
        {
            foreach (var worker in built) worker?.Dispose();
            first.Throw();
        }
        ManagedBodyWorker[] complete = [.. built.Select(worker => worker!)];
        var bodies = new SingleBodyEmitter();
        return new ManagedBodyBatchEmitter(complete,
            new BodyWindowRunner(new BodyWindowEmitter(complete, threads), new BodyWindowCompleter(forkSet.Publisher)),
            new ManagedBodyProvider(new RecordedBodyEmitter(bodies), new ReplayedBodyVerifier(bodies),
                new RestoredBodyVerifier()));
    }
}
