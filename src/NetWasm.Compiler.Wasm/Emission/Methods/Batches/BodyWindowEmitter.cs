// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

internal sealed class BodyWindowEmitter(ManagedBodyWorker[] workers, ILargeStackWorkRunner threads) : IBodyWindowEmitter
{
    private readonly ManagedBodyWorker[] _workers = workers ?? throw new ArgumentNullException(nameof(workers));
    private readonly ILargeStackWorkRunner _threads = threads ?? throw new ArgumentNullException(nameof(threads));

    public void Emit(EmittedWindow window, Func<ManagedBodyWorker, int, ManagedBodyEmission> emit, Action? alongside)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(emit);
        var next = -1;
        void Work(ManagedBodyWorker worker)
        {
            while (true)
            {
                var index = Interlocked.Increment(ref next);
                if (index >= window.Count) return;
                window.Owners[index] = worker;
                try
                {
                    worker.Logger.BeginMethod(window.Start + index);
                    try { window.Results[index] = emit(worker, window.Start + index); }
                    finally { worker.Logger.EndMethod(); }
                }
                catch (Exception exception)
                {
                    window.Failures[index] = ExceptionDispatchInfo.Capture(exception);
                }
            }
        }
        // One worker works on the calling thread, as hosts without threads require, after the work alongside.
        if (_workers.Length == 1 || window.Count <= 1 && alongside is null)
        {
            alongside?.Invoke();
            Work(_workers[0]);
            return;
        }
        // Large-stack threads: emitting a method recurses as deep as its code nests. The work alongside is the first
        // item, so its failure is the one thrown.
        var helpers = Math.Min(_workers.Length, window.Count);
        if (alongside is null)
        {
            _threads.Run(helpers, workerIndex => Work(_workers[workerIndex]));
            return;
        }
        _threads.Run(helpers + 1, item =>
        {
            if (item == 0) alongside();
            else Work(_workers[item - 1]);
        });
    }
}
