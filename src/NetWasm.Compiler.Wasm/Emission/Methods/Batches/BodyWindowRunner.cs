// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

// A window is consumed while the workers emit the next: consuming (with compiled units on, capturing each body's
// unit) took 58 s of the issue-253 three-app's O0 emission on the calling thread while the workers waited. A window
// is emitted only once the one before it is replayed and its layouts published, and bodies are consumed in order,
// so the module is what consuming each window before emitting the next gives.
internal sealed class BodyWindowRunner(IBodyWindowEmitter windows, IBodyWindowCompleter completions) : IBodyWindowRunner
{
    private readonly IBodyWindowEmitter _windows = windows ?? throw new ArgumentNullException(nameof(windows));
    private readonly IBodyWindowCompleter _completions =
        completions ?? throw new ArgumentNullException(nameof(completions));

    public void Run(int count, Func<ManagedBodyWorker, int, ManagedBodyEmission> emit,
        Action<int, ManagedBodyEmission> consume, Action<int, IReadOnlyList<ManagedBodyEmission>>? prepare)
    {
        ArgumentNullException.ThrowIfNull(consume);
        if (count == 0) return;
        var window = new EmittedWindow(0, Math.Min(EmittedWindow.Capacity, count));
        _windows.Emit(window, emit, alongside: null);
        while (true)
        {
            var results = _completions.Complete(window);
            var start = window.Start;
            void Consume()
            {
                prepare?.Invoke(start, results);
                for (var offset = 0; offset < results.Length; offset++)
                    consume(start + offset, results[offset]);
            }
            var nextStart = start + results.Length;
            if (nextStart >= count)
            {
                Consume();
                return;
            }
            window = new EmittedWindow(nextStart, Math.Min(EmittedWindow.Capacity, count - nextStart));
            _windows.Emit(window, emit, Consume);
        }
    }
}
