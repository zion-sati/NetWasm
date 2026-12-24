// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

internal sealed class BodyWindowCompleter(IManagedLayoutForkPublisher layouts) : IBodyWindowCompleter
{
    private readonly IManagedLayoutForkPublisher _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public ManagedBodyEmission[] Complete(EmittedWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        var failedIndex = Array.FindIndex(window.Failures, failure => failure is not null);
        var logLimit = failedIndex < 0 ? window.Count : failedIndex + 1;
        for (var index = 0; index < logLimit; index++)
            window.Owners[index]!.Logger.Replay(window.Start + index);
        if (failedIndex >= 0)
            window.Failures[failedIndex]!.Throw();
        _layouts.Publish();
        return window.Results;
    }
}
